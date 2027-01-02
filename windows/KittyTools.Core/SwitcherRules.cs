// 窗口切换器（插件，PLAN-v55）的规则（纯函数，配单测 WindowSwitcherTests，期望值照 mac）：照 mac DockPreview/WindowSwitcher.swift 的
// ordered / grouped / keeps / initialSelection / merged / searched / holding / digits 和按键那一段，f50c5fbe。
// 和 mac 不一样的：
// - 状态只有露着、已最小化、在别的桌面（Windows 没有「隐藏程序」，也没有「没有窗口的程序」）；
// - 「同一个程序」按 App 这个键认（exe 路径，商店应用是 AUMID），不按进程：一个程序常常好几个进程，任务栏也是这么分组的；
// - 最近用过：Ranks 把「前台换过来的先后」（精确到窗口，Kitty 开着之后记的）排在前面，没记到的露着的窗口按系统的前后跟在后面
//   （mac 0.12.1 起也按窗口记，WindowRecency）。置顶的窗口在系统的前后里永远在最前，只看前后会把它一直当成「刚用过的」。
namespace KittyTools.Core;

public enum SwitcherState
{
    Shown,
    Minimized,
    Elsewhere,
}

/// <summary>
/// 切换器里的一扇窗口。App：同一个程序的键；Frame：看得见的框（屏幕坐标，物理像素；最小化的是还原以后的框），没有是空的。
/// </summary>
public sealed record SwitcherEntry(nint Id, string App, string AppName, string Title, SwitcherState State, RectD Frame)
{
    /// <summary>卡片、格子、行上写的：窗口标题，没标题写程序名。</summary>
    public string Label => Title.Length > 0 ? Title : AppName;

    public SwitcherBox Size => new(Frame.Width, Frame.Height);
}

/// <summary>面板开着时一个键要做的事。</summary>
public enum SwitcherCommand
{
    None,
    Next,
    Previous,

    /// <summary>合成一格时在选中那个程序的窗口里往后 / 往前挑。</summary>
    CycleNext,
    CyclePrevious,
    Left,
    Right,
    Up,
    Down,
    Commit,
    Cancel,
    Close,
    Minimize,
    Quit,
    Hide,
    FullScreen,
    Search,

    /// <summary>清掉搜索、回到全部。</summary>
    EndSearch,

    /// <summary>直接切到第几张（几用 SwitcherRules.Digit 再问一次）。</summary>
    Pick,
}

public static class SwitcherRules
{
    /// <summary>角标、启动器副标题、读屏里写的状态；露着的没有。</summary>
    public static string? StateName(SwitcherState state) => state switch
    {
        SwitcherState.Minimized => T("已最小化"),
        SwitcherState.Elsewhere => T("在别的桌面"),
        _ => null,
    };

    /// <summary>启动器那一行的副标题：程序名，最小化、在别的桌面的再带上；窗口没标题时标题已经是程序名，只写状态。</summary>
    public static string LauncherSubtitle(SwitcherEntry entry)
        => string.Join(" · ", new[] { entry.Title.Length > 0 ? entry.AppName : null, StateName(entry.State) }.OfType<string>());

    // ---- 先后

    /// <summary>
    /// 每扇窗口的名次（小的在前）：recorded 是前台换过来的先后（最近的在前），在里面的按它；没记到的只排露着的，按 windows 给的先后
    /// （系统从上到下）跟在后面。别的没有名次，Ordered 按程序的先后排它们。
    /// </summary>
    public static Dictionary<nint, int> Ranks(IReadOnlyList<SwitcherEntry> windows, IReadOnlyList<nint> recorded)
    {
        var listed = windows.Select(window => window.Id).ToHashSet();
        var order = recorded.Where(listed.Contains).Distinct().ToList();
        var known = order.ToHashSet();
        order.AddRange(windows.Where(window => window.State == SwitcherState.Shown && !known.Contains(window.Id)).Select(window => window.Id));
        return order.Select((id, rank) => (id, rank)).ToDictionary(item => item.id, item => item.rank);
    }

    /// <summary>程序最近用过的先后：按它名次最靠前的那扇排。</summary>
    public static List<string> RecentApps(IReadOnlyList<SwitcherEntry> windows, IReadOnlyDictionary<nint, int> ranks)
        => windows.Where(window => ranks.ContainsKey(window.Id)).OrderBy(window => ranks[window.Id]).Select(window => window.App).Distinct().ToList();

    /// <summary>
    /// 排：有名次的按名次，没有的（别的桌面、最小化）跟在后面，按程序最近用过的先后，同一个程序的保持给来的顺序。
    /// 刚最小化掉的不排在用过的窗口前面（mac recentFirst：不然「上一扇」是刚收起来的那扇），挪到最后一扇用过的后面。
    /// tuckedLast：最小化的挪到最后。byApp：按程序分组。
    /// </summary>
    public static List<SwitcherEntry> Ordered(
        IReadOnlyList<SwitcherEntry> entries, IReadOnlyDictionary<nint, int> ranks, IReadOnlyList<string> recent,
        bool tuckedLast = false, bool byApp = false)
    {
        var apps = recent.Distinct().Select((app, index) => (app, index)).ToDictionary(item => item.app, item => item.index);
        // OrderBy 是稳定的：一样的保持给来的先后
        var tiered = entries
            .OrderBy(entry => tuckedLast && entry.State == SwitcherState.Minimized ? 1 : 0)
            .ThenBy(entry => ranks.GetValueOrDefault(entry.Id, int.MaxValue))
            .ThenBy(entry => ranks.ContainsKey(entry.Id) ? 0 : apps.GetValueOrDefault(entry.App, int.MaxValue))
            .ToList();
        var last = tiered.FindLastIndex(entry =>
            entry.State == SwitcherState.Shown || (entry.State == SwitcherState.Elsewhere && ranks.ContainsKey(entry.Id)));
        // 排序是稳定的：最小化的挪到这一段的末尾，别的不动
        tiered = tiered.Take(last + 1).OrderBy(entry => entry.State == SwitcherState.Minimized ? 1 : 0).Concat(tiered.Skip(last + 1)).ToList();
        return byApp ? Grouped(tiered) : tiered;
    }

    /// <summary>按程序分组：程序按它头一张的位置排，组里保持原来的先后。</summary>
    public static List<SwitcherEntry> Grouped(IReadOnlyList<SwitcherEntry> entries)
        => entries.GroupBy(entry => entry.App).SelectMany(group => group).ToList();

    /// <summary>
    /// 一开始选中哪张（entries 按最近用过排）：排第一的是前台程序露着的那扇（就是现在用着的）时选第二张（上一扇），否则第一张。
    /// </summary>
    public static int InitialSelection(IReadOnlyList<SwitcherEntry> entries, string? front)
        => entries.Count > 1 && entries[0].App == front && entries[0].State == SwitcherState.Shown ? 1 : 0;

    /// <summary>
    /// 列不列这一扇（设置里的筛选）：别的桌面上的、最小化的看开关；别的屏幕上的 = 窗口中心落在另一块屏上——不知道在哪的、
    /// 中心不在任何一块屏上的照列。
    /// </summary>
    public static bool Keeps(SwitcherEntry window, SwitcherOptions options, RectD screen, IReadOnlyList<RectD> screens)
    {
        if ((window.State == SwitcherState.Elsewhere && !options.OtherDesktops) ||
            (window.State == SwitcherState.Minimized && options.Tucked == SwitcherTucked.Hide))
        {
            return false;
        }

        if (options.OtherScreens || window.Frame.Width <= 0 || window.Frame.Height <= 0)
        {
            return true;
        }

        // 右边、下边不算在里面（两块屏挨着时，中心正好在缝上的算后面那块；同 mac 的 CGRect.contains）
        bool Holds(RectD rect) => window.Frame.MidX >= rect.X && window.Frame.MidX < rect.Right &&
                                  window.Frame.MidY >= rect.Y && window.Frame.MidY < rect.Bottom;
        return Holds(screen) || !screens.Any(Holds);
    }

    /// <summary>
    /// 这扇前面有没有别的进程的窗口压着它（windows 从最前到最后，只含普通窗口；它不在里面就是没有）。自己的对话框压着不算。
    /// mac DockWindows.isCovered。
    /// </summary>
    public static bool IsCovered(nint id, IEnumerable<(nint Id, uint Process, RectD Frame)> windows)
    {
        var above = new List<(nint Id, uint Process, RectD Frame)>();
        foreach (var window in windows)
        {
            if (window.Id == id)
            {
                // 挨着边不算压着（同 CGRect.intersects）
                return above.Any(other => other.Process != window.Process &&
                                          other.Frame.X < window.Frame.Right && window.Frame.X < other.Frame.Right &&
                                          other.Frame.Y < window.Frame.Bottom && window.Frame.Y < other.Frame.Bottom);
            }

            above.Add(window);
        }

        return false;
    }

    /// <summary>同一个程序合成一格（图标样式）：每个程序留排在最前的那张当这一格，Members 是它所有的（顺序不变）。</summary>
    public static (List<SwitcherEntry> Cells, Dictionary<string, List<SwitcherEntry>> Members) Merged(IReadOnlyList<SwitcherEntry> entries)
    {
        var groups = entries.GroupBy(entry => entry.App).Select(group => group.ToList()).ToList();
        return (groups.Select(list => list[0]).ToList(), groups.ToDictionary(list => list[0].App));
    }

    public static int IndexOf(IReadOnlyList<SwitcherEntry> entries, nint id)
    {
        for (var index = 0; index < entries.Count; index++)
        {
            if (entries[index].Id == id)
            {
                return index;
            }
        }

        return -1;
    }

    // ---- 搜索（启动器里搜窗口也用它）

    /// <summary>
    /// 一扇窗口包成启动器的一条：标题和程序名都能搜，中文另有拼音全拼和首字母（同启动器别的结果）。拼音转写一条要一会儿，开始搜的时候算好、
    /// 别每打一个字都算。图标由调用方补上。
    /// </summary>
    public static LauncherItem ToLauncher(SwitcherEntry entry)
    {
        var names = new List<string>();
        var initials = new List<string>();
        foreach (var text in new[] { entry.Title, entry.AppName }.Where(text => text.Length > 0))
        {
            var found = LauncherMatch.SearchTerms(text, chinese: null, english: text);
            names.AddRange(found.Names);
            initials.AddRange(found.Initials);
        }

        return new LauncherItem
        {
            Kind = LauncherKind.Window,
            Target = entry.Id.ToString(System.Globalization.CultureInfo.InvariantCulture),
            Title = entry.Label,
            Subtitle = LauncherSubtitle(entry),
            Names = names,
            Initials = initials,
        };
    }

    /// <summary>
    /// 搜索：对上的按好坏排、一样好的保持原来的先后；空的给原样。合成一格时格里每一扇都比，给出的是这一格里对得最好的那扇
    /// （调用方让这一格摆它），一样好时留现在摆的。terms 是先算好的（没有的当场算）。
    /// </summary>
    public static List<SwitcherEntry> Searched(
        IReadOnlyList<SwitcherEntry> entries, string query,
        IReadOnlyDictionary<string, List<SwitcherEntry>>? members = null,
        IReadOnlyDictionary<nint, LauncherItem>? terms = null)
    {
        if (LauncherMatch.Tokens(query).Length == 0)
        {
            return entries.ToList();
        }

        double Score(SwitcherEntry entry)
            => LauncherMatch.Score(query, terms?.GetValueOrDefault(entry.Id) ?? ToLauncher(entry));

        return entries
            .Select(entry =>
            {
                var others = members?.GetValueOrDefault(entry.App)?.Where(member => member.Id != entry.Id) ?? Enumerable.Empty<SwitcherEntry>();
                // MaxBy 遇到相等的留前面的：现在摆的那扇排在最前
                return others.Prepend(entry).Select(member => (Entry: member, Score: Score(member))).MaxBy(item => item.Score);
            })
            .Where(item => item.Score > 0)
            .OrderByDescending(item => item.Score)
            .Select(item => item.Entry)
            .ToList();
    }

    // ---- 启动器里的那几行

    /// <summary>启动器里最多列几扇（mac windowLimit）。</summary>
    public const int LauncherLimit = 6;

    /// <summary>启动器搜到的窗口（rows 是 ToLauncher 建好的、按最近用过排）：对得好的在前，一样好的保持原来的先后。</summary>
    public static List<(LauncherItem Item, double Score)> LauncherMatches(IReadOnlyList<LauncherItem> rows, string query)
        => rows.Select(row => (Item: row, Score: LauncherMatch.Score(query, row)))
            .Where(row => row.Score > 0)
            .OrderByDescending(row => row.Score)
            .Take(LauncherLimit)
            .ToList();

    /// <summary>
    /// 窗口和菜单项排进启动器的结果：head 是本地结果那一段，tail 是浏览历史、补全提示、兜底搜索那一段。有本地结果时窗口接在它们后面、
    /// 菜单项前面；没有时，对得好的（词首以上，60 分起）排第一行——Enter 就切过去，切窗口不会误按什么——只是中间对上的排在兜底后面
    /// （浏览器的标题长，要拿去网上搜的词常被它接住）。
    /// </summary>
    public static List<LauncherItem> PlaceInLauncher(
        IReadOnlyList<LauncherItem> head, IReadOnlyList<(LauncherItem Item, double Score)> windows,
        IReadOnlyList<LauncherItem> menus, IReadOnlyList<LauncherItem> tail)
    {
        var strong = windows.Where(window => head.Count == 0 && window.Score >= 60).Select(window => window.Item).ToList();
        var others = windows.Skip(strong.Count).Select(window => window.Item).Concat(menus).ToList();
        return strong.Concat(MenuSearch.Place(head, others, tail)).ToList();
    }

    // ---- 按键

    /// <summary>
    /// 快捷键里要一直按着的修饰键（Shift 不算：它是往回挑）；连按两下的、单个功能键、从别处打开的没有 → 空，面板一直开着。
    /// </summary>
    public static HotKeyModifiers Holding(HotKeyModifiers modifiers) => modifiers & ~HotKeyModifiers.Shift;

    /// <summary>还按着（要按着的一个都没松）。</summary>
    public static bool IsHolding(HotKeyModifiers holding, HotKeyModifiers pressed) => (pressed & holding) == holding;

    /// <summary>1–9（上面一排和小键盘）→ 第几张；0 不算。按键位认：法语键盘上不按 Shift 打出来的是 &amp; é " 这些。</summary>
    public static int? Digit(uint key) => key switch
    {
        >= 0x31 and <= 0x39 => (int)(key - 0x30),
        >= 0x61 and <= 0x69 => (int)(key - 0x60),
        _ => null,
    };

    private const uint VkTab = 0x09;
    private const uint VkEnter = 0x0D;
    private const uint VkEscape = 0x1B;
    private const uint VkSpace = 0x20;
    private const uint VkDivide = 0x6F;
    private const uint VkSlash = 0xBF;

    /// <summary>美式键盘上数字 1 左边那颗（VK_OEM_3，跟着键盘布局走）。</summary>
    public const uint VkBacktick = 0xC0;

    /// <summary>
    /// 面板开着时（没在搜）按下 key 做什么。pressed：此刻按着的修饰键；opener：打开它的那个组合（从别处打开的是 default）；
    /// merged：同一个程序合成一格着。Windows 的键码跟着键盘布局走，字母就是打出来的字。
    /// ponytail: 「/」只认美式布局上的那颗和小键盘的；它在别的位置的布局（德语、法语）上只有小键盘那颗管用，要都认得就按布局查（VkKeyScan）。
    /// </summary>
    public static SwitcherCommand CommandFor(uint key, HotKeyModifiers pressed, HotKeyChord opener, bool merged)
    {
        // 按着 Shift 往回挑（快捷键自己带 Shift 的不算）
        var back = (pressed & HotKeyModifiers.Shift) != 0 && (opener.Modifiers & HotKeyModifiers.Shift) == 0;
        var opens = key == opener.VirtualKey;
        if (key == VkBacktick && !opens && merged)
        {
            return back ? SwitcherCommand.CyclePrevious : SwitcherCommand.CycleNext;
        }

        if (opens || key is VkTab or VkBacktick)
        {
            return back ? SwitcherCommand.Previous : SwitcherCommand.Next;
        }

        switch (key)
        {
            case 0x25:
                return SwitcherCommand.Left;
            case 0x26:
                return SwitcherCommand.Up;
            case 0x27:
                return SwitcherCommand.Right;
            case 0x28:
                return SwitcherCommand.Down;
            case VkEnter or VkSpace:
                return SwitcherCommand.Commit;
            case VkEscape:
                return SwitcherCommand.Cancel;
        }

        // 多按了 Ctrl / Win（快捷键自己要按着的不算）：只有 Ctrl+W 有用，收起、不切。按 opener 算、不按「还要不要按着」算：
        // 「保持开着」时手还按着那个键也照样认 W、Q
        var extra = pressed & (HotKeyModifiers.Control | HotKeyModifiers.Win) & ~Holding(opener.Modifiers);
        if (extra != HotKeyModifiers.None)
        {
            return extra == HotKeyModifiers.Control && key == 'W' ? SwitcherCommand.Cancel : SwitcherCommand.None;
        }

        return Digit(key) is not null
            ? SwitcherCommand.Pick
            : key switch
            {
                'W' => SwitcherCommand.Close,
                'M' => SwitcherCommand.Minimize,
                'Q' => SwitcherCommand.Quit,
                'H' => SwitcherCommand.Hide,
                'F' => SwitcherCommand.FullScreen,
                VkSlash or VkDivide => SwitcherCommand.Search,
                _ => SwitcherCommand.None,
            };
    }

    /// <summary>
    /// 搜着时的键：Enter 切过去、Esc 清掉搜索、Tab 和 ↑↓ 挑、Ctrl+W 收起；别的（打的字，← → 挪光标）归搜索框，给 None。
    /// 输入法组着字时一个都不该问到这里。
    /// </summary>
    public static SwitcherCommand SearchCommandFor(uint key, HotKeyModifiers pressed) => key switch
    {
        VkEnter => SwitcherCommand.Commit,
        VkEscape => SwitcherCommand.EndSearch,
        VkTab => (pressed & HotKeyModifiers.Shift) != 0 ? SwitcherCommand.Previous : SwitcherCommand.Next,
        0x26 => SwitcherCommand.Previous,
        0x28 => SwitcherCommand.Next,
        'W' when (pressed & HotKeyModifiers.Control) != 0 => SwitcherCommand.Cancel,
        _ => SwitcherCommand.None,
    };

    /// <summary>按住不放连着来的也算数的（挑来挑去的那几个）；别的只认第一下。</summary>
    public static bool Repeats(SwitcherCommand command)
        => command is >= SwitcherCommand.Next and <= SwitcherCommand.Down;
}
