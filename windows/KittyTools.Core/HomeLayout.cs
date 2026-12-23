// 主界面（托盘左键，PLAN-v10 §5，照 mac Shell/HomePanel.swift 的 enum Home）的纯函数，配单测：
// 分节（只有一格的节不画标题、连着的并成一行）、每行哪几格、面板多高、选中怎么移动、贴着任务栏摆在哪。
// 尺寸是 DIP：mac 的数按 PLAN-v7 §2 1:1 换算（格子 92 × 76、面板 488，PLAN-v45 对齐 mac；原来 104 × 78）。字号照刻度最小 12（mac 11）：
// 名字放不下时同 mac 先缩（最多缩到 0.85，mac minimumScaleFactor），缩到底还放不下（英文）整块面板的格子高一行、名字折两行（FitsOneLine）；
// 一行里一格快捷键都没有时这一行不留快捷键那行小字的高（RowHeight，mac 产品体检 V4）。
// 自己挑、自己排（PLAN-v29 M1 M2，mac ab0614f7 442973a1 1a197929，issue #60）：藏掉的格子、挪过的先后、按不按功能分组、
// 放上来的启动器命令（HomeArrangement、Arranged、Ordered、Merged、PinnedCommands；单色图标 mac d59f21eb 删了，图标一律家族色的色块）。
// 编号就是 HomeTile.Id；存的是一行一个编号
// （Settings.HomeOrder / HomeHidden / HomeCommands，同 mac 的存法），读的时候不信它（Ids）：这一版不认识的编号留着、不画，写回去时接在后面。
namespace KittyTools.Core;

/// <summary>
/// 一格。Id 是执行时认的（全局动作名，extra:* 这几个钉图项，或放上来的启动器命令的编号）。主界面只放点一下就做的动作，开关不占格子
/// （mac 0.9.0，REVIEW R88）。
/// </summary>
public sealed record HomeTile(string Id, string Title, string Glyph, string Family, string? Key = null)
{
    /// <summary>新功能（WhatsNew）：名字前面一个强调色小圆点。</summary>
    public bool IsNew { get; init; }

    /// <summary>名字放不下全称时的短说法（mac Home.shortTitle，只有英文用得着）；悬停提示、读屏照旧用 Title。</summary>
    public string? ShortTitle { get; init; }

    /// <summary>格子里写的名字。</summary>
    public string Label => ShortTitle ?? Title;
}

/// <summary>
/// 一节；Title 为 null 不画标题（只有一格的节并成的那一行）。Plugin：插件的格子，收进最后一节「插件」。
/// Commands：放上来的启动器命令（PLAN-v29 M2），单独一节「命令」，在功能之后、插件之前。
/// </summary>
public sealed record HomeSection(string? Title, IReadOnlyList<HomeTile> Tiles, bool Plugin = false, bool Commands = false);

/// <summary>
/// 主界面怎么排（PLAN-v29 M1，mac Home.Layout）：挪过的先后、藏掉的格子（都是 HomeTile.Id）、按不按功能分组。
/// 不做「统一用强调色」：强调色只标现在该操作的东西（同 mac）。
/// </summary>
public sealed record HomeArrangement(IReadOnlyList<string> Order, IReadOnlySet<string> Hidden, bool Grouped = true)
{
    public static readonly HomeArrangement Default = new(Array.Empty<string>(), new HashSet<string>(StringComparer.Ordinal));

    /// <summary>设置里存的样子（一行一个编号）。从导入、同步来的，不信它（HomeLayout.Ids）。</summary>
    public static HomeArrangement Parse(string? order, string? hidden, bool grouped)
        => new(HomeLayout.Ids(order), HomeLayout.Ids(hidden).ToHashSet(StringComparer.Ordinal), grouped);
}

public enum HomeMove
{
    Left,
    Right,
    Up,
    Down,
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
    public const int Columns = 5;

    /// <summary>一格（mac Home.tile 92 × 76）：图标顶 9 + 色块 30 + 6 + 名字一行 16 + 1 + 快捷键 13，留 1。</summary>
    public const double TileWidth = 92;
    public const double TileHeight = 76;

    /// <summary>名字的第二行（mac Home.secondLine 13 是 11 号字的一行；这里 12 号字一行 16）。</summary>
    public const double SecondLine = 16;

    /// <summary>快捷键那一行小字占的高（字 13 + 上面 1，mac Home.keyLine）：一行里一格都没有快捷键时这一行不留它。</summary>
    public const double KeyLine = 14;

    /// <summary>名字放不下时最多缩到几成（mac minimumScaleFactor 0.85），再放不下就折行（整块面板）/ 截断。</summary>
    public const double MinTitleScale = 0.85;

    /// <summary>「新」的小圆点 6 + 和名字的间距 3（mac fitsOneLine 让出的 9）。</summary>
    public const double NewDotRoom = 9;

    public const double Gap = 2;
    public const double Inset = 10;
    public const double Top = 4;
    public const double Bottom = 6;
    public const double TitleHeight = 24;

    /// <summary>节标题离格子那一块左边多少（再加 Inset = 16，和底栏、别的面板的分组标题一条线，mac 产品体检 V4，原来 20）。</summary>
    public const double TitleIndent = 6;
    public const double UntitledGap = 6;

    /// <summary>「N 个功能关着 · 管理…」那一行（mac Home.noteHeight 26）。</summary>
    public const double NoteHeight = 26;
    public const double BarHeight = 36;

    /// <summary>离任务栏 12（同系统的音量 / 网络面板）。</summary>
    public const double TaskbarGap = 12;

    public static double Width => Inset * 2 + Columns * TileWidth + (Columns - 1) * Gap;

    /// <summary>插件那一节的标题（同设置侧栏那一组的名字，mac Home.pluginsTitle）。</summary>
    public static string PluginsTitle => T("插件");

    /// <summary>放上来的启动器命令那一节（PLAN-v29 M2，mac Home.commandsTitle）。</summary>
    public static string CommandsTitle => T("命令");

    /// <summary>格子全藏光了时中间那一块（只有一颗「编辑主界面…」，mac Home.emptyHeight）。</summary>
    public const double EmptyHeight = 64;

    /// <summary>一份设置最多认这么多个编号（主界面全开不到 40 格；文件、同步来的再多也不读，mac maxIDs）。</summary>
    public const int MaxIds = 400;

    /// <summary>
    /// 主界面里不放的动作（mac Home.unlisted）：「打开主界面」自己；「钉住剪贴板内容」（剪贴板历史面板里就能钉）；「记下选中的字」（第 8 批，mac 同）。
    /// 「暂停 / 继续录制」「屏幕边缘的便签」原来也不放，PLAN-v45 照 mac 放回来（暂停 / 继续只在录着时列，Lists）。
    /// 「粘贴下一条」（PLAN-v40 R201，mac b6e5cc9a）只在排着粘贴队列时有用：这时托盘菜单最上面就是它，主界面的格子不跟着一会儿多一格一会儿少一格。
    /// 窗口切换器的两项按住修饰键才有意义，点格子没有可松的键；窗口布局的十九项会让插件那一节多出一大片，它们在托盘菜单的子菜单、启动器、
    /// 快捷键里（PLAN-v54；这两个插件的动作名照 mac HotKeyAction 先写上）。
    /// </summary>
    public static readonly IReadOnlySet<string> Unlisted = new HashSet<string>(StringComparer.Ordinal)
    {
        "home", "pinClipboard", "noteFromSelection", "pasteNext", "windowSwitcher", "windowSwitcherApp",
        "layoutLeftHalf", "layoutRightHalf", "layoutTopHalf", "layoutBottomHalf", "layoutTopLeft", "layoutTopRight", "layoutBottomLeft",
        "layoutBottomRight", "layoutFirstThird", "layoutCenterThird", "layoutLastThird", "layoutFirstTwoThirds", "layoutLastTwoThirds",
        "layoutMaximize", "layoutAlmostMaximize", "layoutCenter", "layoutRestore", "layoutPreviousDisplay", "layoutNextDisplay",
    };

    /// <summary>这一刻列不列这一格（mac LauncherItem.ActionState.lists）：「暂停 / 继续录制」只在录屏、录音录着时列，别的一直列。</summary>
    public static bool Lists(string action, bool recording) => action != "recordPause" || recording;

    /// <summary>
    /// 分节：空的节去掉；两格以上的节照原样带标题；只有一格的节不画标题，和前面同样不画标题的并成一行（同 mac Home.sections）。
    /// 插件的格子不分节，按原来的先后全收进最后一节「插件」，只添加了一个也带标题（mac 0.9.0，REVIEW R88）。
    /// </summary>
    public static List<HomeSection> Sections(IEnumerable<HomeSection> sections) => Arranged(sections, HomeArrangement.Default);

    /// <summary>
    /// 排之前的节（mac Home.sections 里收插件的那一段）：功能的节照原样；放上来的命令收成一节「命令」、插件收成最后一节「插件」，
    /// 都按原来的先后。空的节去掉（设置里列格子也用它）。
    /// </summary>
    public static List<HomeSection> Grouped(IEnumerable<HomeSection> sections)
    {
        var result = new List<HomeSection>();
        var commands = new List<HomeTile>();
        var plugins = new List<HomeTile>();
        foreach (var section in sections)
        {
            if (section.Plugin)
            {
                plugins.AddRange(section.Tiles);
            }
            else if (section.Commands)
            {
                commands.AddRange(section.Tiles);
            }
            else if (section.Tiles.Count > 0)
            {
                result.Add(section);
            }
        }

        if (commands.Count > 0)
        {
            result.Add(new HomeSection(CommandsTitle, commands, Commands: true));
        }

        if (plugins.Count > 0)
        {
            result.Add(new HomeSection(PluginsTitle, plugins, Plugin: true));
        }

        return result;
    }

    /// <summary>
    /// 照 layout 排（mac Home.arranged）：藏掉的去掉；照挪过的先后排，没挪过的跟在挪过的后面、照原来的先后（新加的功能、刚添加的插件
    /// 就落在那一节最后）。不分组时一整片、没有节标题。分组时功能只剩一格的节不画标题、和前面同样是一格的并成一行；
    /// 插件、命令那两节一直带标题（只有一格也带）。
    /// </summary>
    public static List<HomeSection> Arranged(IEnumerable<HomeSection> sections, HomeArrangement layout)
    {
        var kept = Grouped(sections)
            .Select(group => group with { Tiles = group.Tiles.Where(tile => !layout.Hidden.Contains(tile.Id)).ToList() })
            .ToList();
        var ordered = Ordered(kept, layout.Order, layout.Grouped);
        if (!layout.Grouped)
        {
            return ordered.Where(group => group.Tiles.Count > 0).Select(group => new HomeSection(null, group.Tiles)).ToList();
        }

        var result = new List<HomeSection>();
        foreach (var group in ordered.Where(group => group.Tiles.Count > 0))
        {
            if (group.Plugin || group.Commands || group.Tiles.Count > 1)
            {
                result.Add(group);
            }
            else if (result.Count > 0 && result[^1].Title is null)
            {
                result[^1] = new HomeSection(null, result[^1].Tiles.Concat(group.Tiles).ToList());
            }
            else
            {
                result.Add(new HomeSection(null, group.Tiles));
            }
        }

        return result;
    }

    /// <summary>
    /// 照挪过的先后排（mac Home.ordered；面板和设置里的列表共用）：每节里挪过的在前、按挪过的先后，没挪过的跟在后面、照原来的先后。
    /// 不分组时并成一节（标题空着）、整片一起排；没挪过的（以后新加的格子、钉图那两项）跟在它原来那一节里挪过的最后一格后面，
    /// 不掉到整片最后（那一节一格都没挪过的才排到最后）。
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
            // 排序键：挪过的位置（没挪过的取这一节挪过的最后一格的位置，排在它后面）、原来的先后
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
    /// 分组时在一节里挪完之后的全部先后（mac Home.merged）：flat 是不分组时的整片先后，只把这一节的几格按新先后填回它们原来占的位置，
    /// 别的格子位置不动——分组时挪一下，不会冲掉不分组时排好的跨节先后。
    /// </summary>
    public static List<string> Merged(IReadOnlyList<string> flat, IReadOnlyList<string> section)
    {
        var ids = section.ToHashSet(StringComparer.Ordinal);
        var next = 0;
        return flat.Select(id => ids.Contains(id) && next < section.Count ? section[next++] : id).ToList();
    }

    /// <summary>
    /// 设置里挪完一节之后要存的先后（mac MenuBarPage.save）：不分组时就是整片的新先后；分组时只把这一节按新先后填回不分组时
    /// 它们占的位置（Merged）。原来存着、这一版不认识的接在后面（OrderText）。catalog：设置里列的全部格子（Grouped 过的）。
    /// </summary>
    public static string Reordered(IReadOnlyList<HomeSection> catalog, HomeArrangement layout, IReadOnlyList<string> changed)
    {
        var order = layout.Grouped
            ? Merged(Ordered(catalog, layout.Order, grouped: false)[0].Tiles.Select(tile => tile.Id).ToList(), changed)
            : changed.ToList();
        return OrderText(order, layout.Order);
    }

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

    /// <summary>藏 / 显示一格之后藏掉的那一份。</summary>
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

    /// <summary>放上 / 拿掉一条命令（启动器 Ctrl+K、设置里的列表、格子右键）：放上接在最后，拿掉删掉那一行；返回要存的字。</summary>
    public static string SetPinned(string? stored, string id, bool pinned)
    {
        var ids = PinnedCommands(stored).Where(item => item != id).ToList();
        if (pinned)
        {
            ids.Add(id);
        }

        return string.Join("\n", ids);
    }

    /// <summary>「托盘 ›」那一行行尾、子页页头那一句（mac MenuBarPage.value）：主界面藏了几格（这一版认识的才算）。</summary>
    public static string Summary(string? hidden, IEnumerable<string> known)
    {
        var count = Ids(hidden).Intersect(known, StringComparer.Ordinal).Count();
        return count == 0 ? T("全部显示") : T("藏了 {0} 格", count);
    }

    /// <summary>每一行有哪几格（全部格子按顺序从 0 编号；每节自己折行，一行最多 Columns 格）。</summary>
    public static List<int[]> Rows(IReadOnlyList<HomeSection> sections)
    {
        var rows = new List<int[]>();
        var next = 0;
        foreach (var section in sections)
        {
            for (var start = 0; start < section.Tiles.Count; start += Columns)
            {
                var count = Math.Min(Columns, section.Tiles.Count - start);
                rows.Add(Enumerable.Range(next + start, count).ToArray());
            }

            next += section.Tiles.Count;
        }

        return rows;
    }

    /// <summary>格子里名字能用多宽：格子宽减左右各 3；带「新」的小圆点再让出 NewDotRoom（mac Home.fitsOneLine）。</summary>
    public static double TitleRoom(bool isNew) => TileWidth - 6 - (isNew ? NewDotRoom : 0);

    /// <summary>
    /// 名字一行放得下（mac Home.fitsOneLine）：textWidth 是 12 号字量出来的宽。mac 按原大小比；Windows 的字大一号，
    /// 中文七八个字（「划词翻译并替换」、带「新」的圆点时）原大小差一点点，按缩到 MinTitleScale 还放不下才算放不下——
    /// 不然中文面板会因为一格整块变高；缩一点点照 mac minimumScaleFactor 画。
    /// </summary>
    public static bool FitsOneLine(double textWidth, bool isNew) => textWidth * MinTitleScale <= TitleRoom(isNew);

    /// <summary>格子的高（mac Home.tileHeight）：有一格的名字一行放不下（英文），整块面板的格子都高一行，排得齐。</summary>
    public static double TileHeightFor(bool wraps) => TileHeight + (wraps ? SecondLine : 0);

    /// <summary>一行的高（mac Home.rowHeight）：整块面板的格子一样高；一行里一格快捷键都没有时不留快捷键那行小字（产品体检 V4）。</summary>
    public static double RowHeight(IEnumerable<HomeTile> row, double tileHeight)
        => row.Any(tile => tile.Key is not null) ? tileHeight : tileHeight - KeyLine;

    /// <summary>一节分成的几行（每行最多 Columns 格，mac Home.chunks）。</summary>
    public static List<List<HomeTile>> Chunks(IReadOnlyList<HomeTile> tiles)
    {
        var rows = new List<List<HomeTile>>();
        for (var start = 0; start < tiles.Count; start += Columns)
        {
            rows.Add(tiles.Skip(start).Take(Columns).ToList());
        }

        return rows;
    }

    /// <summary>
    /// 第 index 格的左上角和这一行的高，相对格子那一块（含 Inset / Top 的内边距）：选中高亮滑到这里、跟着这一行变高变矮（PLAN-v11 C2，
    /// mac 的高亮是滑过去的）。排法同 Height 和 HomePanel.Render：有标题的节先让出标题高，没标题的（第一节除外）先让出 UntitledGap，
    /// 一行 Columns 格、每行按 RowHeight。
    /// </summary>
    public static (double X, double Y, double Height) TileOrigin(IReadOnlyList<HomeSection> sections, int index, double tileHeight = TileHeight)
    {
        var y = Top;
        var start = 0;
        for (var section = 0; section < sections.Count; section++)
        {
            y += sections[section].Title is not null ? TitleHeight : section == 0 ? 0 : UntitledGap;
            var rows = Chunks(sections[section].Tiles);
            for (var row = 0; row < rows.Count; row++)
            {
                var height = RowHeight(rows[row], tileHeight);
                if (index < start + rows[row].Count)
                {
                    return (Inset + (index - start) * (TileWidth + Gap), y, height);
                }

                y += height + Gap;
                start += rows[row].Count;
            }

            y -= rows.Count > 0 ? Gap : 0;
        }

        return (Inset, Top, tileHeight);
    }

    /// <summary>
    /// 面板的高（mac Home.height）：格子那一块（全藏光了是「编辑主界面…」那一块，emptied）+「N 个功能关着」那一行（有才有）+ 底栏。
    /// tileHeight：名字折两行时是 TileHeightFor(true)。
    /// </summary>
    public static double Height(IReadOnlyList<HomeSection> sections, int offCount, bool emptied = false, double tileHeight = TileHeight)
    {
        var height = Top + Bottom;
        for (var index = 0; index < sections.Count; index++)
        {
            height += sections[index].Title is not null ? TitleHeight : index == 0 ? 0 : UntitledGap;
            var rows = Chunks(sections[index].Tiles);
            height += rows.Sum(row => RowHeight(row, tileHeight)) + (rows.Count - 1) * Gap;
        }

        if (sections.Count == 0 && emptied)
        {
            height += EmptyHeight;
        }

        return height + (offCount > 0 ? NoteHeight : 0) + BarHeight;
    }

    /// <summary>
    /// 选中怎么移动：←→ 按顺序挨个走、到头回绕（Tab / Shift+Tab 同）；↑↓ 换行，列不变，那一行短就落在它最后一格，
    /// 第一行 / 最后一行不动。还没选中时按什么都是第一格；一格都没有时 null。
    /// </summary>
    public static int? Moved(int? selection, HomeMove move, IReadOnlyList<int[]> rows)
    {
        var count = rows.Sum(row => row.Length);
        if (count == 0)
        {
            return null;
        }

        if (selection is not { } current)
        {
            return 0;
        }

        var row = -1;
        var column = -1;
        for (var index = 0; index < rows.Count && row < 0; index++)
        {
            column = Array.IndexOf(rows[index], current);
            if (column >= 0)
            {
                row = index;
            }
        }

        if (row < 0)
        {
            return 0;
        }

        return move switch
        {
            HomeMove.Left => (current - 1 + count) % count,
            HomeMove.Right => (current + 1) % count,
            HomeMove.Up when row > 0 => rows[row - 1][Math.Min(column, rows[row - 1].Length - 1)],
            HomeMove.Down when row < rows.Count - 1 => rows[row + 1][Math.Min(column, rows[row + 1].Length - 1)],
            _ => current,
        };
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
