// App 快捷键面板的分组、排版、搜索、按修饰键筛（PLAN-v32，照 mac AppShortcuts/AppShortcutsView.swift 的 AppShortcutsModel /
// AppShortcutsLayout 纯函数部分，0.10.2 改版 ef706e0c / 82cd340f）：
// - 按顶层菜单分组（Groups），一组里进了子菜单先起一行小标题、子菜单里的项缩进（Lines）；mac 收起系统「移动与调整大小」那一段
//   Windows 没有（没有系统往每个程序菜单里加的子菜单），不收；
// - 不画卡片，像菜单那样连续分栏（Flow）：组排到栏底放不下就接到下一栏（栏顶写「续」），各栏差不多一样高；栏底不留光杆组名和
//   子菜单小标题，组尾不只剩 1 条；栏宽按这个程序最长的一行量（BaseWidth，量字的函数由 App 给，单测用 Estimate）；
//   最宽占屏幕可见区的 90%、最高 80%，放得下就用最少的栏（只有一栏、又有两个以上菜单时分两栏），放不下用最多的栏、竖着滚（Make）；
//   搜索时面板大小、最多几栏照打开时的，对上的排进放得下的最少栏（Fitting）；
// - 搜索（Filter）：按空白分词，每个词是标题、子菜单、菜单名（中文另认拼音全拼）某一个的一段，或者（≥ 2 个字时）首字母缩写的开头；
// - 按着那个键再按住别的修饰键时只亮带着它们的行（Lit，mac 拍板 F2）。
// 尺寸都是 DIP。纯函数，配单测 AppShortcutsTests。
namespace KittyTools.Core;

/// <summary>一个顶层菜单的一组（Id 认菜单栏里第几个：两个同名的菜单也分得开）。</summary>
public sealed record MenuGroup(int Id, string Title, IReadOnlyList<MenuShortcut> Items);

public enum MenuLineKind
{
    /// <summary>组名（顶层菜单）；Flag = 接着上一栏那一组往下（写「续」）。</summary>
    Menu,

    /// <summary>子菜单的小标题（写 Item 那一条的 Path）。</summary>
    Submenu,

    /// <summary>一条快捷键；Flag = 在子菜单里（缩进、带引导线）。</summary>
    Item,
}

/// <summary>栏里的一行：哪一种、第几组（看得见的那几组里）、组里第几条。</summary>
public readonly record struct MenuLine(MenuLineKind Kind, int Group, int Item, bool Flag)
{
    public static MenuLine Heading(int group, bool continued) => new(MenuLineKind.Menu, group, 0, continued);

    public static MenuLine Submenu(int group, int item) => new(MenuLineKind.Submenu, group, item, false);

    public static MenuLine Row(int group, int item, bool nested) => new(MenuLineKind.Item, group, item, nested);

    public bool IsMenu => Kind == MenuLineKind.Menu;

    public bool IsItem => Kind == MenuLineKind.Item;
}

/// <summary>排好的样子：各栏、量出来的栏宽、最高那一栏的高、面板的宽高（DIP）。</summary>
public sealed record ShortcutsLayout(IReadOnlyList<IReadOnlyList<MenuLine>> Columns, double Base, double ContentHeight, double Width, double Height)
{
    /// <summary>放不下、要竖着滚。</summary>
    public bool Scrolls => ContentHeight > Height - AppShortcutsLayout.Header - AppShortcutsLayout.Padding * 2 + 0.5;

    /// <summary>画的时候每栏多宽：面板比各栏加起来宽（只有一栏被最窄宽度撑开，或搜索后栏少了）时把栏放宽铺开，最多 2 倍。</summary>
    public double ColumnWidth
    {
        get
        {
            if (Columns.Count == 0)
            {
                return Base;
            }

            var count = Columns.Count;
            var room = (Width - AppShortcutsLayout.Padding * 2 - (count - 1) * AppShortcutsLayout.Gap) / count;
            return Math.Min(Math.Max(Base, room), Base * 2);
        }
    }
}

/// <summary>一行搜索用的字：折叠过的标题、子菜单、菜单名（含拼音全拼）和首字母缩写（标题的、拼音的）。</summary>
public sealed record MenuSearchKey(IReadOnlyList<string> Names, IReadOnlyList<string> Initials)
{
    public static MenuSearchKey For(MenuShortcut item)
    {
        var texts = new List<string> { item.Title, item.Menu };
        texts.AddRange(item.Path);
        var pinyins = texts.Select(text => Pinyin.For(text)).Where(pinyin => pinyin.HasValue).Select(pinyin => pinyin!.Value).ToList();
        var names = texts.Concat(pinyins.Select(pinyin => pinyin.Full)).Select(text => LauncherMatch.Fold(text)).Where(name => name.Length > 0).ToList();
        var initials = new[] { LauncherMatch.Initials(item.Title) }.Concat(pinyins.Select(pinyin => pinyin.Initials))
            .Where(value => value.Length > 0).ToList();
        return new MenuSearchKey(names, initials);
    }
}

public static class AppShortcutsLayout
{
    /// <summary>
    /// 栏宽按这个程序最长的一行量，夹在这两个数之间（mac 210…300）。最宽多 20：快捷键写成「Ctrl+Shift+」（Windows 的键上印的是字，
    /// 没有 ⌃⇧ 这种符号），比 mac 一串符号宽得多，夹到 300 时长一点的标题全被截。
    /// </summary>
    public const double MinColumnWidth = 210;
    public const double MaxColumnWidth = 320;

    /// <summary>栏间距（中间一根发丝线）。</summary>
    public const double Gap = 28;
    public const double Padding = 16;

    /// <summary>顶上那一行（高 32）连同它下面的间距（mac 46）；一行的高（mac 22）。</summary>
    public const double Header = 46;
    public const double RowHeight = 22;

    /// <summary>组名上面空的（栏顶那个不空）。</summary>
    public const double GroupGap = 8;

    /// <summary>子菜单里的项缩进。</summary>
    public const double Indent = 12;

    /// <summary>主键那一格最窄多宽（mac 18）：主键在这一格里靠左，一栏里的主键对成一列。</summary>
    public const double KeySlot = 18;

    /// <summary>标题和快捷键之间至少空多少；两段式的两段之间。</summary>
    public const double TitleGap = 12;
    public const double PartGap = 6;

    /// <summary>一条都没有 / 读不到时的大小（mac 380 × 210）。</summary>
    public const double EmptyWidth = 380;
    public const double EmptyHeight = 210;

    /// <summary>面板最窄多宽（mac 440）：顶上那一行（图标、名字、条数、搜索框）放得下。</summary>
    public const double MinWidth = 440;

    /// <summary>按顶层菜单分组，保持菜单里的先后（同一个菜单的连着放；几路读到的同号菜单分开，窗口里的按钮都在一组）。</summary>
    public static List<MenuGroup> Groups(IEnumerable<MenuShortcut> shortcuts)
    {
        var result = new List<MenuGroup>();
        foreach (var shortcut in shortcuts)
        {
            var bar = shortcut.Source switch
            {
                MenuSource.Control => 3000,
                MenuSource.Catalog => 2000,
                MenuSource.Automation => 1000,
                _ => 0,
            } + (shortcut.Source != MenuSource.Control && shortcut.Location.Count > 0 ? shortcut.Location[0] : 0);
            if (result.Count > 0 && result[^1].Id == bar)
            {
                var last = result[^1];
                result[^1] = last with { Items = last.Items.Append(shortcut).ToList() };
            }
            else
            {
                result.Add(new MenuGroup(bar, shortcut.Menu, new[] { shortcut }));
            }
        }

        return result;
    }

    /// <summary>一组里排进栏的各行（组名不算，排的时候加）：进了一个子菜单先起一行小标题，子菜单里的项缩进。</summary>
    public static List<List<MenuLine>> Lines(IReadOnlyList<MenuGroup> groups)
    {
        var result = new List<List<MenuLine>>();
        for (var group = 0; group < groups.Count; group++)
        {
            var items = groups[group].Items;
            var lines = new List<MenuLine>();
            var index = 0;
            while (index < items.Count)
            {
                var path = items[index].Path;
                if (path.Count == 0)
                {
                    lines.Add(MenuLine.Row(group, index, nested: false));
                    index++;
                    continue;
                }

                var run = 1;
                while (index + run < items.Count && items[index + run].Path.SequenceEqual(path))
                {
                    run++;
                }

                lines.Add(MenuLine.Submenu(group, index));
                for (var item = index; item < index + run; item++)
                {
                    lines.Add(MenuLine.Row(group, item, nested: true));
                }

                index += run;
            }

            result.Add(lines);
        }

        return result;
    }

    /// <summary>一行占多高：组名不在栏顶时上面空 GroupGap。</summary>
    public static double LineHeight(MenuLine line, bool top) => line.IsMenu && !top ? RowHeight + GroupGap : RowHeight;

    /// <summary>
    /// 栏宽：量最长的一行（标题 + 快捷键），夹在 MinColumnWidth…MaxColumnWidth。measure(字, 是不是主键)：主键用 SemiBold 量。
    /// 画出来和量的差一两个 DIP，多留 10。
    /// </summary>
    public static double BaseWidth(IEnumerable<MenuShortcut> items, Func<string, bool, double> measure)
    {
        double widest = 0;
        foreach (var item in items)
        {
            var parts = item.Keys.Split(' ', StringSplitOptions.RemoveEmptyEntries).Select(part =>
            {
                var (modifiers, key) = MenuText.Split(part);
                var prefix = modifiers.Count == 0 ? 0 : measure(string.Join("+", modifiers) + "+", false);
                return prefix + Math.Max(KeySlot, measure(key, true));
            }).ToList();
            var keys = parts.Sum() + Math.Max(parts.Count - 1, 0) * PartGap;
            var title = measure(item.DisplayTitle, false) + (item.Path.Count == 0 ? 0 : Indent);
            widest = Math.Max(widest, title + TitleGap + keys);
        }

        return Math.Min(Math.Max(Math.Ceiling(widest) + 10, MinColumnWidth), MaxColumnWidth);
    }

    /// <summary>估一段字多宽（正文 14 号 Segoe UI）：中日韩全角字按 14，别的按 7.5（主键 8）。单测和量不了字时用。</summary>
    public static double Estimate(string text, bool strong)
        => text.Sum(character => character >= 0x2E80 ? 14.0 : strong ? 8.0 : 7.5);

    /// <summary>内容最高多高：屏幕可见区高的 80% 减去四周和顶上一行。</summary>
    public static double MaxBody(double availableHeight) => Math.Max(RowHeight * 6, availableHeight * 0.8 - Header - Padding * 2);

    /// <summary>
    /// 打开时的排版（groups：各组排进栏的行，不含组名）：最宽占可见区 90%、最高 80%；栏数取放得下的最少栏（只有一栏、又有两个以上
    /// 菜单时分两栏，免得一栏被撑宽、标题和快捷键隔得老远），都放不下就最多栏、竖着滚。
    /// </summary>
    public static ShortcutsLayout Make(IReadOnlyList<IReadOnlyList<MenuLine>> groups, double baseWidth, double availableWidth, double availableHeight)
    {
        if (groups.Count == 0)
        {
            return new ShortcutsLayout(Array.Empty<IReadOnlyList<MenuLine>>(), baseWidth, 0, EmptyWidth, EmptyHeight);
        }

        var maxColumns = Math.Max(1, (int)((availableWidth * 0.9 - Padding * 2 + Gap) / (baseWidth + Gap)));
        var maxBody = MaxBody(availableHeight);
        var best = Flow(groups, maxColumns);
        for (var count = 1; count < maxColumns; count++)
        {
            var tried = Flow(groups, count);
            if (tried.Height <= maxBody)
            {
                best = count == 1 && groups.Count > 1 ? Flow(groups, 2) : tried;
                break;
            }
        }

        var columns = best.Columns.Count;
        var width = Math.Max(MinWidth, Padding * 2 + columns * baseWidth + (columns - 1) * Gap);
        var height = Padding * 2 + Header + Math.Min(best.Height, maxBody);
        return new ShortcutsLayout(best.Columns, baseWidth, best.Height, width, height);
    }

    /// <summary>
    /// 搜索时：大小、最多几栏照打开时的，对上的那些排进放得下的最少栏（面板不跟着结果变大变小；不直接排满打开时的栏数，
    /// 免得几条结果摊到每一栏、出只有 1 行的「续」）。
    /// </summary>
    public static ShortcutsLayout Fitting(IReadOnlyList<IReadOnlyList<MenuLine>> groups, int columns, double baseWidth, double width, double height)
    {
        if (groups.Count == 0)
        {
            return new ShortcutsLayout(Array.Empty<IReadOnlyList<MenuLine>>(), baseWidth, 0, width, height);
        }

        var body = height - Header - Padding * 2;
        var most = Math.Max(columns, 1);
        (IReadOnlyList<IReadOnlyList<MenuLine>> Columns, double Height)? fitted = null;
        for (var count = 1; count < most; count++)
        {
            var tried = Flow(groups, count);
            if (tried.Height <= body + 0.5)
            {
                fitted = tried;
                break;
            }
        }

        var flowed = fitted ?? Flow(groups, most);
        return new ShortcutsLayout(flowed.Columns, baseWidth, flowed.Height, width, height);
    }

    /// <summary>
    /// 按先后一栏栏往下排，排进最多 count 栏里最矮的样子（二分找每栏的上限，各栏就差不多一样高）：组排到栏底放不下就接到下一栏，
    /// 下一栏顶上写组名「续」（接着的是子菜单里的项时，小标题也再写一遍）；栏底不留光杆组名（组名下面不到 2 条就整个挪走），
    /// 组尾不只剩 1 条（前面够 3 条时拉 1 条下去）；子菜单的小标题不留在栏底。
    /// </summary>
    public static (IReadOnlyList<IReadOnlyList<MenuLine>> Columns, double Height) Flow(IReadOnlyList<IReadOnlyList<MenuLine>> groups, int count)
    {
        var lines = new List<MenuLine>();
        for (var group = 0; group < groups.Count; group++)
        {
            lines.Add(MenuLine.Heading(group, continued: false));
            lines.AddRange(groups[group]);
        }

        double ColumnHeight(IReadOnlyList<MenuLine> column)
        {
            double sum = 0;
            for (var index = 0; index < column.Count; index++)
            {
                sum += LineHeight(column[index], index == 0);
            }

            return sum;
        }

        List<List<MenuLine>> Fill(double limit)
        {
            var pending = new List<MenuLine>(lines);
            var columns = new List<List<MenuLine>>();
            var current = new List<MenuLine>();
            double used = 0;
            var index = 0;
            while (index < pending.Count)
            {
                var line = pending[index];
                var top = current.Count == 0;
                if (!top && used + LineHeight(line, top: false) > limit)
                {
                    var carry = new List<MenuLine>();
                    var heading = current.FindLastIndex(item => item.IsMenu);
                    var after = heading >= 0 ? current.Skip(heading + 1).Count(item => item.IsItem) : int.MaxValue;
                    var remaining = 2;
                    if (!line.IsMenu)
                    {
                        remaining = 0;
                        for (var next = index; next < pending.Count && !pending[next].IsMenu; next++)
                        {
                            if (pending[next].IsItem)
                            {
                                remaining++;
                            }
                        }
                    }

                    if (remaining < 2 && after >= 3)
                    {
                        // 组尾只剩 1 条：前面拉 1 条下去（连着它上面的小标题）
                        while (current.Count > 0)
                        {
                            var last = current[^1];
                            current.RemoveAt(current.Count - 1);
                            carry.Insert(0, last);
                            if (last.IsItem)
                            {
                                break;
                            }
                        }
                    }
                    else if (heading > 0 && (after < 2 || remaining < 2))
                    {
                        // 组名下面不到 2 条，或者前面匀不出 1 条给组尾：整段挪到下一栏
                        carry = current.GetRange(heading, current.Count - heading);
                        current.RemoveRange(heading, current.Count - heading);
                    }

                    while (current.Count > 0 && current[^1].Kind == MenuLineKind.Submenu)
                    {
                        carry.Insert(0, current[^1]);
                        current.RemoveAt(current.Count - 1);
                    }

                    // 接下去的那条在子菜单里时，它的小标题是这一栏里最后一个（拉下去的那几行还排在 pending 里 index 前面，
                    // 别从 pending 找：会找到拉下去的那个小标题，同一栏里出两个一样的行；mac 2026-11-20 评审）
                    MenuLine? lastSubmenu = null;
                    for (var back = current.Count - 1; back >= 0; back--)
                    {
                        if (current[back].Kind == MenuLineKind.Submenu)
                        {
                            lastSubmenu = current[back];
                            break;
                        }
                    }

                    columns.Add(current);
                    current = new List<MenuLine>();
                    used = 0;
                    var first = carry.Count > 0 ? carry[0] : line;
                    if (!first.IsMenu)
                    {
                        current.Add(MenuLine.Heading(first.Group, continued: true));
                        used = RowHeight;
                        if (first is { Kind: MenuLineKind.Item, Flag: true } && lastSubmenu is { } submenu && submenu.Group == first.Group)
                        {
                            current.Add(submenu);
                            used += RowHeight;
                        }
                    }

                    pending.InsertRange(index, carry);
                    continue;
                }

                current.Add(line);
                used += LineHeight(line, top);
                index++;
            }

            if (current.Count > 0)
            {
                columns.Add(current);
            }

            return columns;
        }

        // 下限 3 行：栏顶的「续」+ 小标题 + 一条放得下，每一栏都排进至少一条，一定排得完
        var low = RowHeight * 3;
        double high = lines.Sum(line => LineHeight(line, top: false));
        for (var round = 0; round < 24 && high - low > 0.5; round++)
        {
            var middle = (low + high) / 2;
            if (Fill(middle).Count <= count)
            {
                high = middle;
            }
            else
            {
                low = middle;
            }
        }

        var result = Fill(high).Select(column => (IReadOnlyList<MenuLine>)column).ToList();
        return (result, result.Count == 0 ? 0 : result.Max(column => ColumnHeight(column)));
    }

    /// <summary>搜索：每个词都是某个名字的一段，或者（≥ 2 个字时）某个首字母缩写的开头（同启动器的粗筛）；没有对上的行的组整组去掉。</summary>
    public static List<MenuGroup> Filter(IReadOnlyList<MenuGroup> groups, string query, Func<MenuShortcut, MenuSearchKey> key)
    {
        var tokens = LauncherMatch.Tokens(query);
        if (tokens.Length == 0)
        {
            return groups.ToList();
        }

        var result = new List<MenuGroup>();
        foreach (var group in groups)
        {
            var items = group.Items.Where(item =>
            {
                var terms = key(item);
                return tokens.All(token => terms.Names.Any(name => name.Contains(token, StringComparison.Ordinal)) ||
                                           (token.Length >= 2 && terms.Initials.Any(initials => initials.StartsWith(token, StringComparison.Ordinal))));
            }).ToList();
            if (items.Count > 0)
            {
                result.Add(group with { Items = items });
            }
        }

        return result;
    }

    /// <summary>
    /// 这一行亮着（mac 拍板 F2）：没按住别的修饰键；或者它的快捷键（两段式看第一段）带着按住的那个键（hold，「Ctrl」）和另外按住的几个。
    /// </summary>
    public static bool Lit(MenuShortcut item, string hold, IReadOnlySet<string> held)
    {
        if (held.Count == 0)
        {
            return true;
        }

        var first = item.Keys.Split(' ', 2)[0];
        var modifiers = MenuText.Split(first).Modifiers;
        return modifiers.Contains(hold) && held.All(name => modifiers.Contains(name));
    }

    /// <summary>
    /// 留住时按的组合可能对得上的写法（mac candidates）：HotKeyRules 的写法之外，主键盘的 = 键菜单里多写成「Ctrl++」（放大），
    /// 小键盘的 + - 写成「Num +」「Num -」。
    /// </summary>
    public static IReadOnlyList<string> Candidates(uint virtualKey, HotKeyModifiers modifiers)
    {
        var plain = HotKeyRules.Format(virtualKey, modifiers);
        var alias = virtualKey switch
        {
            0xBB => "+",
            0x6B => "Num +",
            0x6D => "Num -",
            _ => null,
        };
        return alias is null ? new[] { plain } : new[] { plain, MenuText.Prefix(modifiers) + alias };
    }

    /// <summary>
    /// 留住时交给搜索框、不当成程序快捷键的组合（mac editsText）：编辑文字的 Ctrl+A / C / V / X / Z / Y、Ctrl+Shift+Z、
    /// Ctrl（加不加 Shift）+ 退格 / Delete / 方向键 / Home / End，和收起面板的 Ctrl+W。不然在资源管理器里打着字按 Ctrl+Z，会撤销上一次文件操作。
    /// </summary>
    public static bool EditsText(uint virtualKey, HotKeyModifiers modifiers)
    {
        var control = modifiers == HotKeyModifiers.Control;
        var controlShift = modifiers == (HotKeyModifiers.Control | HotKeyModifiers.Shift);
        var editing = virtualKey is 0x41 or 0x43 or 0x56 or 0x58 or 0x5A or 0x59 or 0x57;
        var movement = virtualKey is 0x08 or 0x2E or 0x25 or 0x26 or 0x27 or 0x28 or 0x24 or 0x23;
        return (control && editing) || (controlShift && virtualKey == 0x5A) || ((control || controlShift) && movement);
    }
}
