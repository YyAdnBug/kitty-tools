// 主界面（托盘左键，PLAN-v10 §5，照 mac Shell/HomePanel.swift 的 enum Home）的纯函数，配单测：
// 分节、每行哪几个、面板多高、选中怎么移动、贴着任务栏摆在哪，和「常用」「藏掉的」「挪过的先后」这几个设置怎么读怎么写。
// 分主次（PLAN-v54，照 mac 0.12.0 界面做减法 B1）：最上面一排「常用」（最多 5 个大格子：色块 40 + 名字 + 快捷键），和托盘右键菜单
// 第一组是同一份（Settings.HomeFavorites，只收动作）；其余按颜色那几组收成小字（Groups），一组一段、放不下折行、前面一个小方块，不写组名、
// 不写快捷键（在悬停提示里）。原来的节标题、一格的节并成一行、插件单占一节都没有了。
// 尺寸是 DIP，照 mac 的数；字号照刻度（mac 11 → 12、13 → 14）。常用的名字放不下时同 mac 先缩（最多缩到 0.85），缩到底还放不下（英文）
// 整排高一行、名字折两行（FitsOneLine）；一个快捷键都没有时不留快捷键那行小字的高（FavoritesHeight）。
// 量字的宽 Core 做不了：要用到的地方由 App 把「这一个名字 14 号多宽」传进来（measure）。
// 编号就是 HomeTile.Id；存的是一行一个编号（Settings.HomeFavorites / HomeOrder / HomeHidden / HomeCommands，同 mac 的存法），
// 读的时候不信它（Ids）：这一版不认识的编号留着、不画，写回去时接在后面（常用里的丢掉，同 mac）。
namespace KittyTools.Core;

/// <summary>
/// 一个（常用的一格、小字的一项）。Id 是执行时认的（全局动作名，extra:* 这几个钉图项，或放上来的启动器命令的编号）。
/// 主界面只放点一下就做的动作，开关不占位子（mac 0.9.0，REVIEW R88）。
/// </summary>
public sealed record HomeTile(string Id, string Title, string Glyph, string Family, string? Key = null)
{
    /// <summary>归哪一组（HomeLayout.Groups 里的一个，中文原文；HomeLayout.GroupOf 给）。</summary>
    public string Group { get; init; } = HomeLayout.CommandsGroup;

    /// <summary>新功能（WhatsNew）：名字前面一个强调色小圆点。</summary>
    public bool IsNew { get; init; }

    /// <summary>名字放不下全称时的短说法（mac Home.shortTitle，只有英文用得着）；悬停提示、读屏照旧用 Title。</summary>
    public string? ShortTitle { get; init; }

    /// <summary>写出来的名字。</summary>
    public string Label => ShortTitle ?? Title;
}

/// <summary>面板里的一节：最上面的常用（大格子），或者一组小字。Title 面板里不写出来（读屏、设置里的列表用）；常用、不分组时是空的。</summary>
public sealed record HomeSection(string Title, IReadOnlyList<HomeTile> Tiles, bool IsFavorites = false);

/// <summary>
/// 主界面怎么排（mac Home.Layout）：常用（藏掉的已经去掉）、挪过的先后、藏掉的（都是 HomeTile.Id）、按不按功能分组。
/// </summary>
public sealed record HomeArrangement(IReadOnlyList<string> Favorites, IReadOnlyList<string> Order, IReadOnlySet<string> Hidden, bool Grouped = true)
{
    public static readonly HomeArrangement Default = Parse(HomeLayout.DefaultFavorites, null, null, grouped: true);

    /// <summary>设置里存的样子（一行一个编号）。从导入、同步来的，不信它（HomeLayout.Ids、Favorites）。</summary>
    public static HomeArrangement Parse(string? favorites, string? order, string? hidden, bool grouped)
    {
        var gone = HomeLayout.Ids(hidden).ToHashSet(StringComparer.Ordinal);
        return new(HomeLayout.Favorites(favorites, gone), HomeLayout.Ids(order), gone, grouped);
    }
}

public enum HomeMove
{
    Left,
    Right,
    Up,
    Down,
}

/// <summary>一个的高亮块（DIP，相对面板内容的左上角）和它在第几行（HomeLayout.Frames）。</summary>
public readonly record struct HomeFrame(int Row, double X, double Y, double Width, double Height)
{
    public double Center => X + Width / 2;
}

/// <summary>任务栏在工作区的哪条边（主界面从那条边贴出来）。</summary>
public enum TaskbarEdge
{
    Bottom,
    Top,
    Left,
    Right,
}

public static class HomeLayout
{
    /// <summary>常用最多几个（一排放得下的）。</summary>
    public const int MaxFavorites = 5;

    /// <summary>常用的一格（mac Home.tile 92 × 86）：图标顶 9 + 色块 40 + 6 + 名字一行 16 + 1 + 快捷键 13，留 1。</summary>
    public const double TileWidth = 92;
    public const double TileHeight = 86;

    /// <summary>名字的第二行（mac Home.secondLine 13 是 11 号字的一行；这里 12 号字一行 16）。</summary>
    public const double SecondLine = 16;

    /// <summary>快捷键那一行小字占的高（字 13 + 上面 1，mac Home.keyLine）：常用里一个快捷键都没有时不留它。</summary>
    public const double KeyLine = 14;

    /// <summary>名字放不下时最多缩到几成（mac minimumScaleFactor 0.85），再放不下就折行（整排）/ 截断。</summary>
    public const double MinTitleScale = 0.85;

    /// <summary>「新」的小圆点 6 + 和名字的间距 3（mac Home.dotWidth）。</summary>
    public const double DotWidth = 9;

    /// <summary>算面板宽用的格子间距。</summary>
    public const double Gap = 2;
    public const double Inset = 10;
    public const double Top = 8;
    public const double Bottom = 8;

    /// <summary>小字一行的高；一项自己的高亮矮 4（ItemFillHeight）。</summary>
    public const double ItemHeight = 28;
    public const double ItemFillHeight = ItemHeight - 4;

    /// <summary>常用和第一组之间、组和组之间。</summary>
    public const double FavoritesGap = 6;
    public const double GroupGap = 2;

    /// <summary>小字的一项左右各留多少（高亮比字宽出来的）。</summary>
    public const double ItemPadding = 8;

    /// <summary>每组前面那一列：离边 6（+ 内缩 10 = 16，和底栏一条线）、小方块 10、到第一项的高亮 2。</summary>
    public const double MarkerIndent = 6;
    public const double MarkerSide = 10;
    public const double MarkerWidth = MarkerIndent + MarkerSide + 2;

    /// <summary>「N 个功能关着 · 管理…」那一行（mac Home.noteHeight 26）。</summary>
    public const double NoteHeight = 26;
    public const double BarHeight = 36;

    /// <summary>全藏光了时中间那一块（只有一颗「编辑主界面…」，mac Home.emptyHeight）。</summary>
    public const double EmptyHeight = 64;

    /// <summary>离任务栏 12（同系统的音量 / 网络面板）。</summary>
    public const double TaskbarGap = 12;

    /// <summary>内容那一块多宽（mac Home.contentWidth 468）、面板多宽（488）。</summary>
    public static double ContentWidth => MaxFavorites * TileWidth + (MaxFavorites - 1) * Gap;
    public static double Width => ContentWidth + Inset * 2;

    /// <summary>一份设置最多认这么多个编号（主界面全开不到 40 个；文件、同步来的再多也不读，mac maxIDs）。</summary>
    public const int MaxIds = 400;

    /// <summary>没动过时的常用（一行一个动作，mac Home.defaultFavorites）：四个核心功能各一个、快速记一条（便签插件没添加时不出现、不占位）。</summary>
    public const string DefaultFavorites = "clipboard\nlauncher\nscreenshot\nselectionTranslate\nnoteCapture";

    /// <summary>放上来的启动器命令那一组（中文原文，显示时翻）；不归哪个功能的动作也在这里（mac Home.commandsTitle）。</summary>
    public const string CommandsGroup = "命令";

    /// <summary>
    /// 小字那几组的先后（中文原文，显示时翻）：和颜色同一套分法——侧栏的两组、命令、「插件」页的四组（mac Home.familyTitles）。
    /// </summary>
    public static readonly IReadOnlyList<string> Groups = new[] { "文字与搜索", "截图与录制", CommandsGroup }.Concat(PluginCatalog.Groups).ToList();

    /// <summary>
    /// 主界面里不放的动作（mac Home.unlisted）：「打开主界面」自己；「钉住剪贴板内容」（剪贴板历史面板里就能钉）；「记下选中的字」。
    /// 「粘贴下一条」（PLAN-v40 R201）只在排着粘贴队列时有用：这时托盘菜单最上面就是它，主界面不跟着一会儿多一个一会儿少一个。
    /// 窗口切换器的两项按住修饰键才有意义，点格子没有可松的键；窗口布局的十九项会多出一大片，它们在托盘菜单的子菜单、启动器、快捷键里
    /// （这两个插件的动作名照 mac HotKeyAction 先写上）。
    /// </summary>
    public static readonly IReadOnlySet<string> Unlisted = new HashSet<string>(StringComparer.Ordinal)
    {
        "home", "pinClipboard", "noteFromSelection", "pasteNext", "windowSwitcher", "windowSwitcherApp",
        "layoutLeftHalf", "layoutRightHalf", "layoutTopHalf", "layoutBottomHalf", "layoutTopLeft", "layoutTopRight", "layoutBottomLeft",
        "layoutBottomRight", "layoutFirstThird", "layoutCenterThird", "layoutLastThird", "layoutFirstTwoThirds", "layoutLastTwoThirds",
        "layoutMaximize", "layoutAlmostMaximize", "layoutCenter", "layoutRestore", "layoutPreviousDisplay", "layoutNextDisplay",
    };

    /// <summary>这一刻列不列这一个（mac LauncherItem.ActionState.lists）：「暂停 / 继续录制」只在录屏、录音录着时列，别的一直列。</summary>
    public static bool Lists(string action, bool recording) => action != "recordPause" || recording;

    /// <summary>
    /// 一个功能 / 插件（Features.Key）归哪一组（mac Home.familyTitle）：插件归插件页那一组，功能归侧栏那一组；不归哪个功能的归「命令」。
    /// </summary>
    public static string GroupOf(string? feature) => feature switch
    {
        null => CommandsGroup,
        // 功能键和侧栏那一页的 tag 只有它不同名
        "recording" => "截图与录制",
        // 片段是插件（mac 0.12.0），颜色也是「记录与提醒」那一组的
        "snippets" => "记录与提醒",
        _ when PluginCatalog.Group(feature) is { Length: > 0 } group => group,
        _ => SettingsSidebar.GroupTitle(feature) ?? CommandsGroup,
    };

    // ---- 常用（mac 界面做减法 B1）

    /// <summary>能不能放进常用（mac canFavorite）：认识的动作、主界面里列的；暂停 / 继续录制只在录着时才有，不占一个位子。</summary>
    public static bool CanFavorite(string action)
        => action != "recordPause" && !Unlisted.Contains(action) && ActionSections.All.Any(section => section.Actions.Contains(action));

    /// <summary>
    /// 常用（主界面最上面一排、托盘右键菜单第一组读的都是它，mac Home.favorites）：设置是导入、同步来的，不信它——不认识的、重复的、
    /// 放不进来的丢掉，藏掉的不算，最多 MaxFavorites 个；空的 = 一个都没有。功能关着的留在里面、各处自己不画。
    /// </summary>
    public static List<string> Favorites(string? stored, IReadOnlySet<string>? hidden = null)
        => Ids(stored).Where(id => CanFavorite(id) && hidden?.Contains(id) != true).Take(MaxFavorites).ToList();

    /// <summary>
    /// 放进 / 移出之后的常用（mac Home.favoriting）；放不下时 null。接在最后；看不见的（功能关着的）占着位子时先挤掉最后一个，
    /// 不会「明明只有四个却说满了」。
    /// </summary>
    public static List<string>? Favoriting(string action, bool on, IReadOnlyList<string> list, Func<string, bool> isActive)
    {
        var result = list.Where(id => id != action).ToList();
        if (!on)
        {
            return result;
        }

        if (result.Count >= MaxFavorites)
        {
            var unseen = result.FindLastIndex(id => !isActive(id));
            if (unseen < 0)
            {
                return null;
            }

            result.RemoveAt(unseen);
        }

        result.Add(action);
        return result;
    }

    /// <summary>常用满了（只数看得见的，同 Favoriting）：别的图钉、右键「放进常用」灰着。</summary>
    public static bool FavoritesFull(IReadOnlyList<string> favorites, Func<string, bool> isActive) => favorites.Count(isActive) >= MaxFavorites;

    /// <summary>
    /// 升级上来的常用（mac Prefs.migrate 的 homeFavorites 那一段）：主界面不分组、整片排过的，最前面看得见的五个就是他的常用——
    /// 关着的功能、没添加的插件、藏掉的、放不进来的跳过、不占位子；别的情况是 null（照默认的五个）。
    /// 只在升级那一次用（SettingsService 按 Settings.Version）：新版里关掉分组、拖过「其他」写的也是同样几个键，再跑就把常用换成别的了。
    /// </summary>
    public static string? MigratedFavorites(string? order, string? hidden, bool grouped, Func<string, bool> isActive)
    {
        if (grouped || string.IsNullOrEmpty(order))
        {
            return null;
        }

        var first = Favorites(string.Join("\n", Ids(order).Where(isActive)), Ids(hidden).ToHashSet(StringComparer.Ordinal));
        return first.Count == 0 ? null : string.Join("\n", first);
    }

    // ---- 分节

    /// <summary>
    /// 照 layout 排（mac Home.arranged，面板和设置里的列表共用）：常用在最前面自己一节（照常用的先后），其余的分组、照挪过的先后排（Ordered）。
    /// keepsHidden：设置里的列表连藏掉的一起列。空的节不留。
    /// </summary>
    public static List<HomeSection> Arranged(IReadOnlyList<HomeTile> tiles, HomeArrangement layout, bool keepsHidden = false)
    {
        var favorites = layout.Favorites.Select(id => tiles.FirstOrDefault(tile => tile.Id == id)).OfType<HomeTile>().ToList();
        var taken = favorites.Select(tile => tile.Id).ToHashSet(StringComparer.Ordinal);
        var rest = tiles.Where(tile => !taken.Contains(tile.Id) && (keepsHidden || !layout.Hidden.Contains(tile.Id)));
        return Ordered(Families(rest), layout.Order, layout.Grouped)
            .Prepend(new HomeSection(string.Empty, favorites, IsFavorites: true))
            .Where(section => section.Tiles.Count > 0)
            .ToList();
    }

    /// <summary>按颜色那几组分开（mac Home.families）：组内照传进来的先后，空的组没有。</summary>
    public static List<HomeSection> Families(IEnumerable<HomeTile> tiles)
    {
        var all = tiles.ToList();
        return Groups.Select(group => new HomeSection(T(group), all.Where(tile => tile.Group == group).ToList()))
            .Where(section => section.Tiles.Count > 0)
            .ToList();
    }

    /// <summary>
    /// 照挪过的先后排（mac Home.ordered；面板和设置里的列表共用）：每组里挪过的在前、按挪过的先后，没挪过的跟在后面、照原来的先后
    /// （新加的功能、刚添加的插件就落在那一组最后）。不分组时并成一节（名字空着）、整片一起排；没挪过的（以后新加的、钉图那两项）
    /// 跟在它那一组里挪过的最后一个后面，不掉到整片最后（那一组一个都没挪过的才排到最后）。
    /// </summary>
    public static List<HomeSection> Ordered(IReadOnlyList<HomeSection> groups, IReadOnlyList<string> order, bool grouped)
    {
        var rank = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var index = 0; index < order.Count; index++)
        {
            rank.TryAdd(order[index], index);
        }

        List<HomeTile> Sorted(IEnumerable<HomeSection> part)
        {
            // 排序键：挪过的位置（没挪过的取这一组挪过的最后一个的位置，排在它后面）、原来的先后
            var keyed = new List<(HomeTile Tile, int Key, int Unranked, int Offset)>();
            foreach (var group in part)
            {
                var ranks = group.Tiles.Where(tile => rank.ContainsKey(tile.Id)).Select(tile => rank[tile.Id]).ToList();
                var last = ranks.Count > 0 ? ranks.Max() : int.MaxValue;
                foreach (var tile in group.Tiles)
                {
                    var ranked = rank.TryGetValue(tile.Id, out var position);
                    keyed.Add((tile, ranked ? position : last, ranked ? 0 : 1, keyed.Count));
                }
            }

            return keyed.OrderBy(entry => entry.Key).ThenBy(entry => entry.Unranked).ThenBy(entry => entry.Offset)
                .Select(entry => entry.Tile).ToList();
        }

        if (!grouped)
        {
            return new List<HomeSection> { new(string.Empty, Sorted(groups)) };
        }

        return groups.Select(group => group with { Tiles = Sorted(new[] { group }) }).ToList();
    }

    /// <summary>
    /// 分组时在一组里挪完之后的全部先后（mac Home.merged）：flat 是不分组时的整片先后，只把这一组的几个按新先后填回它们原来占的位置，
    /// 别的位置不动——分组时挪一下，不会冲掉不分组时排好的跨组先后。
    /// </summary>
    public static List<string> Merged(IReadOnlyList<string> flat, IReadOnlyList<string> section)
    {
        var ids = section.ToHashSet(StringComparer.Ordinal);
        var next = 0;
        return flat.Select(id => ids.Contains(id) && next < section.Count ? section[next++] : id).ToList();
    }

    /// <summary>
    /// 设置里挪完一组（不是常用）之后要存的先后（mac MenuBarPage.save）：不分组时就是整片的新先后；分组时只把这一组按新先后填回
    /// 不分组时它们占的位置（Merged）。原来存着、这一版不认识的接在后面（OrderText）。catalog：设置里列的全部（常用里的也在）。
    /// </summary>
    public static string Reordered(IReadOnlyList<HomeTile> catalog, HomeArrangement layout, IReadOnlyList<string> changed)
    {
        var order = layout.Grouped
            ? Merged(Ordered(Families(catalog), layout.Order, grouped: false)[0].Tiles.Select(tile => tile.Id).ToList(), changed)
            : changed;
        return OrderText(order, layout.Order);
    }

    // ---- 设置里存的字

    /// <summary>
    /// 一行一个的编号（mac Layout.ids）：去掉首尾空白和空行、重复的只留第一个、超过 MaxIds 的不要、一个编号长过 maxLength 的不要。
    /// ponytail: 长度按 UTF-16 算（mac 按字算），编号基本是 ASCII，脚本路径里有生僻字时上限略紧一点。
    /// </summary>
    public static List<string> Ids(string? stored, int maxLength = 512)
    {
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var result = new List<string>();
        foreach (var line in (stored ?? string.Empty).Split(LineBreaks))
        {
            var id = line.Trim();
            if (id.Length == 0 || id.Length > maxLength || !seen.Add(id))
            {
                continue;
            }

            result.Add(id);
            if (result.Count == MaxIds)
            {
                break;
            }
        }

        return result;
    }

    /// <summary>算换行的字（mac Character.isNewline）。</summary>
    private static readonly char[] LineBreaks = { '\n', '\r', '\v', '\f', '\u0085', '\u2028', '\u2029' };

    /// <summary>藏掉的写回去的字：按编号排好（同步按字节比，别每次换个排法）。</summary>
    public static string HiddenText(IEnumerable<string> hidden) => string.Join("\n", hidden.OrderBy(id => id, StringComparer.Ordinal));

    /// <summary>设置里拖完之后写回去的先后：shown 是这一版认识的、按新先后排好的全部编号；原来存着的、这一版不认识的接在后面。</summary>
    public static string OrderText(IReadOnlyList<string> shown, IReadOnlyList<string> old)
    {
        var known = shown.ToHashSet(StringComparer.Ordinal);
        return string.Join("\n", shown.Concat(old.Where(id => !known.Contains(id))));
    }

    /// <summary>藏 / 显示一个之后藏掉的那一份。</summary>
    public static HashSet<string> Hiding(IReadOnlySet<string> hidden, string id, bool hide)
    {
        var result = new HashSet<string>(hidden, StringComparer.Ordinal);
        if (hide)
        {
            result.Add(id);
        }
        else
        {
            result.Remove(id);
        }

        return result;
    }

    /// <summary>放到主界面的命令（Settings.HomeCommands，一行一个命令表的编号）：自己的脚本按路径编号，可能很深，放宽到 4096（mac 同）。</summary>
    public static List<string> PinnedCommands(string? stored) => Ids(stored, 4096);

    /// <summary>放上 / 拿掉一条命令（启动器 Ctrl+K、设置里的列表、主界面右键）：放上接在最后，拿掉删掉那一行；返回要存的字。</summary>
    public static string SetPinned(string? stored, string id, bool pinned)
    {
        var ids = PinnedCommands(stored).Where(item => item != id).ToList();
        if (pinned)
        {
            ids.Add(id);
        }

        return string.Join("\n", ids);
    }

    /// <summary>「托盘 ›」那一行行尾、子页页头那一句（mac MenuBarPage.value）：主界面藏了几个（这一版认识的才算）。</summary>
    public static string Summary(string? hidden, IEnumerable<string> known)
    {
        var count = Ids(hidden).Intersect(known, StringComparer.Ordinal).Count();
        return count == 0 ? T("全部显示") : T("藏了 {0} 个", count);
    }

    // ---- 排版（measure：一个名字 14 号字一行多宽，App 量）

    /// <summary>小字那一节左边让出多少：不分组时没有小方块，顶到左边。</summary>
    public static double Leading(HomeSection section) => section.Title.Length == 0 ? 0 : MarkerWidth;

    /// <summary>小字的一项有多宽（mac Home.itemWidth）：字 + 左右内缩 +「新」的小圆点；最宽一整行。</summary>
    public static double ItemWidth(double textWidth, bool isNew, double lineWidth)
        => Math.Min(Math.Ceiling(textWidth) + 1 + ItemPadding * 2 + (isNew ? DotWidth : 0), lineWidth);

    /// <summary>这一节里的一项多宽。</summary>
    public static double ItemWidth(HomeSection section, HomeTile tile, Func<HomeTile, double> measure)
        => ItemWidth(measure(tile), tile.IsNew, ContentWidth - Leading(section));

    /// <summary>小字那一节折成几行（mac Home.wrapped，每行是这一节里从第几个起、几个）：挨个往后放，放不下换行。</summary>
    public static List<(int Start, int Count)> Wrapped(HomeSection section, Func<HomeTile, double> measure)
    {
        var width = ContentWidth - Leading(section);
        var lines = new List<(int Start, int Count)>();
        var used = 0.0;
        for (var index = 0; index < section.Tiles.Count; index++)
        {
            var item = ItemWidth(section, section.Tiles[index], measure);
            if (lines.Count > 0 && used + item <= width)
            {
                lines[^1] = (lines[^1].Start, lines[^1].Count + 1);
                used += item;
            }
            else
            {
                lines.Add((index, 1));
                used = item;
            }
        }

        return lines;
    }

    /// <summary>
    /// 每一个的高亮在哪（相对面板内容的左上角，含 Inset / Top；全部按顺序从 0 编号）、在第几行：选中高亮滑到这里，↑↓ 按它的横向中点找
    /// （mac Home.rows 的 rows、centers 和 HomeButton 的底）。常用是整格（一排在内容宽里平均铺开），小字是那一项的宽 × ItemFillHeight。
    /// </summary>
    public static List<HomeFrame> Frames(IReadOnlyList<HomeSection> sections, Func<HomeTile, double> measure, bool wraps)
    {
        var frames = new List<HomeFrame>();
        var y = Top;
        var row = 0;
        for (var index = 0; index < sections.Count; index++)
        {
            var section = sections[index];
            y += Spacing(sections, index);
            if (section.IsFavorites)
            {
                var slot = ContentWidth / section.Tiles.Count;
                var height = FavoritesHeight(section.Tiles, wraps);
                for (var column = 0; column < section.Tiles.Count; column++)
                {
                    frames.Add(new HomeFrame(row, Inset + slot * column + (slot - TileWidth) / 2, y, TileWidth, height));
                }

                y += height;
                row++;
                continue;
            }

            foreach (var (start, count) in Wrapped(section, measure))
            {
                var x = Inset + Leading(section);
                for (var offset = start; offset < start + count; offset++)
                {
                    var width = ItemWidth(section, section.Tiles[offset], measure);
                    frames.Add(new HomeFrame(row, x, y + (ItemHeight - ItemFillHeight) / 2, width, ItemFillHeight));
                    x += width;
                }

                y += ItemHeight;
                row++;
            }
        }

        return frames;
    }

    /// <summary>第 index 节上面空多少（mac Home.spacing）：第一节没有，常用后面 6，组和组之间 2。</summary>
    public static double Spacing(IReadOnlyList<HomeSection> sections, int index)
        => index == 0 ? 0 : sections[index - 1].IsFavorites ? FavoritesGap : GroupGap;

    /// <summary>常用的格子里名字能用多宽：格子宽减左右各 3；带「新」的小圆点再让出 DotWidth（mac Home.fitsOneLine）。</summary>
    public static double TitleRoom(bool isNew) => TileWidth - 6 - (isNew ? DotWidth : 0);

    /// <summary>
    /// 常用的名字一行放得下（mac Home.fitsOneLine）：textWidth 是 12 号字量出来的宽。mac 按原大小比；Windows 的字大一号，
    /// 中文七八个字（「划词翻译并替换」、带「新」的圆点时）原大小差一点点，按缩到 MinTitleScale 还放不下才算放不下——
    /// 不然中文会因为一个名字整排变高；缩一点点照 mac minimumScaleFactor 画。
    /// </summary>
    public static bool FitsOneLine(double textWidth, bool isNew) => textWidth * MinTitleScale <= TitleRoom(isNew);

    /// <summary>
    /// 常用那一排的高（mac Home.favoritesHeight）：有一个的名字一行放不下（wraps，英文），整排都高一行、排得齐；一个快捷键都没有时
    /// 不留快捷键那行小字。
    /// </summary>
    public static double FavoritesHeight(IReadOnlyList<HomeTile> tiles, bool wraps)
        => TileHeight + (wraps ? SecondLine : 0) - (tiles.Any(tile => tile.Key is not null) ? 0 : KeyLine);

    /// <summary>
    /// 面板的高（mac Home.height）：常用一排 + 小字几组（全藏光了是「编辑主界面…」那一块，emptied）+「N 个功能关着」那一行（有才有）+ 底栏。
    /// </summary>
    public static double Height(
        IReadOnlyList<HomeSection> sections, int offCount, Func<HomeTile, double> measure, bool wraps = false, bool emptied = false)
    {
        var height = Top + Bottom;
        for (var index = 0; index < sections.Count; index++)
        {
            height += Spacing(sections, index);
            height += sections[index].IsFavorites
                ? FavoritesHeight(sections[index].Tiles, wraps)
                : Wrapped(sections[index], measure).Count * ItemHeight;
        }

        if (sections.Count == 0 && emptied)
        {
            height += EmptyHeight;
        }

        return height + (offCount > 0 ? NoteHeight : 0) + BarHeight;
    }

    /// <summary>
    /// 选中怎么移动（mac Home.moved）：←→ 按顺序挨个走、到头回绕（Tab / Shift+Tab 同）；↑↓ 换行，落在横向离得最近的那个上（比中点），
    /// 第一行 / 最后一行不动。还没选中时按什么都是第一个；一个都没有时 null。
    /// </summary>
    public static int? Moved(int? selection, HomeMove move, IReadOnlyList<HomeFrame> frames)
    {
        if (frames.Count == 0)
        {
            return null;
        }

        if (selection is not { } current || current < 0 || current >= frames.Count)
        {
            return 0;
        }

        if (move is HomeMove.Left or HomeMove.Right)
        {
            return (current + (move == HomeMove.Right ? 1 : -1) + frames.Count) % frames.Count;
        }

        var row = frames[current].Row + (move == HomeMove.Down ? 1 : -1);
        var landing = Enumerable.Range(0, frames.Count).Where(index => frames[index].Row == row).ToList();
        return landing.Count == 0 ? current : landing.MinBy(index => Math.Abs(frames[index].Center - frames[current].Center));
    }

    /// <summary>任务栏在哪条边：显示器和工作区比，差出来的那条边（没差出来 = 自动隐藏的任务栏，按托盘图标离哪条边近）。</summary>
    public static TaskbarEdge Edge(WorkArea monitor, WorkArea work, int iconX, int iconY)
    {
        if (work.Bottom < monitor.Bottom)
        {
            return TaskbarEdge.Bottom;
        }

        if (work.Top > monitor.Top)
        {
            return TaskbarEdge.Top;
        }

        if (work.Left > monitor.Left)
        {
            return TaskbarEdge.Left;
        }

        if (work.Right < monitor.Right)
        {
            return TaskbarEdge.Right;
        }

        var distances = new[]
        {
            (TaskbarEdge.Bottom, monitor.Bottom - iconY),
            (TaskbarEdge.Top, iconY - monitor.Top),
            (TaskbarEdge.Left, iconX - monitor.Left),
            (TaskbarEdge.Right, monitor.Right - iconX),
        };
        return distances.MinBy(item => item.Item2).Item1;
    }

    /// <summary>
    /// 从托盘打开时面板的左上角（物理像素）：贴着任务栏那条边、离它 gap，另一个方向对着托盘图标（靠通知区那一侧），夹进工作区。
    /// </summary>
    public static (int X, int Y) NearTray(
        WorkArea work, TaskbarEdge edge, int iconLeft, int iconTop, int iconRight, int iconBottom, int width, int height, int gap)
    {
        var (x, y) = edge switch
        {
            // 底 / 顶：右边对着图标右边（通知区在右，面板往左展开）。
            TaskbarEdge.Bottom => (iconRight - width, work.Bottom - gap - height),
            TaskbarEdge.Top => (iconRight - width, work.Top + gap),
            // 左 / 右：底边对着图标底边（通知区在下，面板往上展开）。
            TaskbarEdge.Left => (work.Left + gap, iconBottom - height),
            _ => (work.Right - gap - width, iconBottom - height),
        };
        x = Math.Clamp(x, work.Left + gap, Math.Max(work.Left + gap, work.Right - gap - width));
        y = Math.Clamp(y, work.Top + gap, Math.Max(work.Top + gap, work.Bottom - gap - height));
        return (x, y);
    }
}
