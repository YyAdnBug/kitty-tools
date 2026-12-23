// 剪贴板卡片样式（PLAN-v39，mac issue #88 ClipShelfView / ClipShelfStrip / ClipCard 的尺寸和纯函数）：屏幕底部横跨的一条，
// 顶栏 52 + 一排 236 × 248 的卡。一排卡等宽，第 i 张就在 Inset + i × Stride（置顶的那几张之后多空一段竖线），只建可见区附近的；
// 顶栏中间（搜索框 + 范围 / 收藏夹标签）照两边剩下的分；开对话框时面板往上长。纯函数，配单测（期望值照 mac ClipShelfTests）。
namespace KittyTools.Core;

/// <summary>顶栏的一个标签（mac ShelfTab）：范围（全部、收藏、片段）或一个收藏夹（GroupId 不是 null）。</summary>
public readonly record struct ShelfTab(ClipScope Scope, string? GroupId = null)
{
    /// <summary>收藏夹 = 范围「全部」里按它筛（mac selectTab）。</summary>
    public static ShelfTab Group(string id) => new(ClipScope.All, id);
}

public static class ClipShelfLayout
{
    public const double CardWidth = 236;
    public const double CardHeight = 248;
    /// <summary>卡顶上的色带（来源程序的颜色压低饱和度，写类型、多久前，右上程序图标）。</summary>
    public const double CardBand = 54;
    /// <summary>卡底下一行（字数 / 尺寸 / 文件数，有备注写备注）。</summary>
    public const double CardFooter = 26;

    public const double BarHeight = 52;
    /// <summary>一排卡上下的空：选中圈（外扩 5）要露得出来。</summary>
    public const double StripPadding = 9;
    /// <summary>整块面板的高：顶栏 + 一排卡（318）。</summary>
    public const double Height = BarHeight + CardHeight + StripPadding * 2;

    public const double Gap = 12;
    public const double Inset = 18;
    public const double Stride = CardWidth + Gap;
    /// <summary>置顶的那几张后面多空出来的（中间一道竖线）。</summary>
    public const double Divider = 16;

    /// <summary>面板离可见区左右下的空（mac frame(spanningBottomOf:)）。</summary>
    public const double ScreenMargin = 8;

    /// <summary>
    /// 面板摆在哪（mac OverlayPanel.frame(spanningBottomOf:)）：鼠标所在屏的工作区底部横跨，左右下各留 8；比工作区还高时夹进去。
    /// heightDip 是要的高（开对话框时往上长）；底边不动。
    /// </summary>
    public static PixelRect Frame(WorkArea work, double scale, double heightDip)
    {
        var margin = MonitorLayout.Pixels(ScreenMargin, scale);
        var width = Math.Max(1, work.Width - 2 * margin);
        var height = Math.Clamp(MonitorLayout.Pixels(heightDip, scale), 1, Math.Max(1, work.Height - 2 * margin));
        return new PixelRect(work.Left + margin, work.Bottom - margin - height, width, height);
    }

    /// <summary>第 index 张卡的左边：置顶的那几张之后多一段竖线的空（mac ClipShelfStrip.x）。</summary>
    public static double X(int index, int topped)
        => Inset + index * Stride + (topped > 0 && index >= topped ? Divider : 0);

    /// <summary>整排多宽：到最后一张右边再加 Inset；没有卡是 0。</summary>
    public static double ContentWidth(int count, int topped)
        => count <= 0 ? 0 : X(count - 1, topped) + CardWidth + Inset;

    /// <summary>可见区左边落在第几段（每段一张卡宽）。</summary>
    public static int BandOf(double offset) => Math.Max(0, (int)((offset - Inset) / Stride));

    /// <summary>要建哪几张 [Start, End)：可见区左边在第 band 段、可见区多宽 → 前后各多建 2 张、不越界（mac range）。</summary>
    public static (int Start, int End) Range(int band, double width, int count)
    {
        var visible = (int)Math.Ceiling(width / Stride) + 1;
        var lower = Math.Min(Math.Max(0, band - 2), Math.Max(0, count));
        return (lower, Math.Min(count, Math.Max(lower, band + visible + 2)));
    }

    /// <summary>
    /// 选中的卡露出来要滚到哪（mac revealTarget，同竖排的 ListReveal）：在可见区里不滚（null），挡在左边贴左边、挡在右边贴右边，两头各留 Inset。
    /// </summary>
    public static double? RevealTarget(int index, int topped, double offset, double width)
    {
        var left = X(index, topped);
        var right = left + CardWidth;
        if (left - Inset < offset)
        {
            return Math.Max(0, left - Inset);
        }

        if (right + Inset > offset + width)
        {
            return right + Inset - width;
        }

        return null;
    }

    // ---- 顶栏

    /// <summary>搜索框（胶囊）最窄 / 最宽：放不下时先收收藏夹标签，再让搜索框（最窄到 160）。</summary>
    public const double SearchMin = 260;
    public const double SearchMax = 440;
    public const double SearchFloor = 160;
    /// <summary>中间那一组最窄多宽（最窄的搜索框 + 收成一个的标签按钮）：左边的状态最多让到给它留下这么多。</summary>
    public const double MiddleMin = 160 + 86;
    /// <summary>中间那一组和两边至少隔多远；顶栏左右内边距。</summary>
    public const double Gutter = 16;
    public const double BarPadding = 20;
    public const double MoreWidth = 70;
    public const double SegmentPadding = 6;
    public const double TabSpacing = 2;
    public const double MiddleGap = 10;

    /// <summary>
    /// 顶栏中间那一组怎么分（mac ClipShelfView.middle，#88 S1）：标签先全摆，搜索框放不到 260 时从后往前把收藏夹收进「更多 ▾」；
    /// 收藏夹都收了还放不下（窄屏上多选时左边一排动词），整组收成一个写着当前标签的按钮（Shown 空、More true）；剩下的给搜索框（160–440）。
    /// groups：哪几个标签是收藏夹（能单独收）；current：整组收起时按钮上写的那个标签（按它的宽算）。
    /// </summary>
    public static (double Search, IReadOnlyList<int> Shown, bool More) Middle(
        double available, IReadOnlyList<double> tabWidths, IReadOnlySet<int> groups, int current = 0)
    {
        if (tabWidths.Count == 0)
        {
            return (Math.Min(SearchMax, Math.Max(SearchFloor, available)), Array.Empty<int>(), false);
        }

        var shown = Enumerable.Range(0, tabWidths.Count).ToList();
        var more = false;
        double Segment()
        {
            var button = shown.Count == 0 ? Math.Max(MoreWidth, tabWidths[Math.Clamp(current, 0, tabWidths.Count - 1)]) : more ? MoreWidth : 0;
            var cells = shown.Count + (more ? 1 : 0);
            return SegmentPadding + shown.Sum(index => tabWidths[index]) + button + Math.Max(cells - 1, 0) * TabSpacing + MiddleGap;
        }

        while (available - Segment() < SearchMin && shown.LastOrDefault(groups.Contains, -1) is var drop && drop >= 0)
        {
            shown.Remove(drop);
            more = true;
        }

        if (available - Segment() < SearchMin)
        {
            shown.Clear();
            more = true;
        }

        return (Math.Min(SearchMax, Math.Max(SearchFloor, available - Segment())), shown, more);
    }

    /// <summary>
    /// 列表样式的搜索线右边摆着标签时（PLAN-v48，mac ClipboardPanelView.searchBar）：输入框（连粉色标签）和标签一共能用多宽——
    /// 搜索线的宽去掉左右内边距 18 × 2 和线头（符号 20 + 右边 6 + 间距 6）。交给 Middle 分，输入框至少 260。
    /// </summary>
    public static double ListRoom(double line) => line - 2 * 18 - (20 + 6 + 6);

    /// <summary>
    /// 中间那一组往哪挪（mac middleShift）：放在正中；正中会压到左边 / 右边时挪到挨着它（两边各留 Gutter），两边都压到时贴左边。返回相对正中的偏移。
    /// </summary>
    public static double MiddleShift(double panel, double left, double right, double middle)
    {
        var centered = (panel - middle) / 2;
        var minX = BarPadding + left + Gutter;
        var maxX = panel - BarPadding - right - Gutter - middle;
        return Math.Max(Math.Min(centered, maxX), minX) - centered;
    }

    /// <summary>
    /// 对话框怎么摆（mac dialogLayout，#88 K2）：card 是对话框的高，limit 是这一块最多能多高。放得下时面板往上长 card、对话框贴着顶栏；
    /// 放不下（矮屏、高的对话框）长到 limit 为止，对话框往下压到卡上（Above 变小）。Room = 面板往上长多少。
    /// </summary>
    public static (double Room, double Above) DialogLayout(double card, double limit)
        => (Math.Min(card, Math.Max(0, limit - Height)), Math.Min(Height, Math.Max(0, limit - card)));

    // ---- 标签

    /// <summary>
    /// 顶栏摆的标签（mac shelfTabs）：全部 · 收藏 · 各个收藏夹（按拖动顺序）· 片段（片段关着时没有）；剪贴板关着、只剩片段时一个都不摆。
    /// </summary>
    public static IReadOnlyList<ShelfTab> Tabs(ClipPanelMode mode, IReadOnlyList<string> groupIds)
    {
        if (!mode.ShowsHistory)
        {
            return Array.Empty<ShelfTab>();
        }

        var tabs = new List<ShelfTab> { new(ClipScope.All), new(ClipScope.Favorites) };
        tabs.AddRange(groupIds.Select(ShelfTab.Group));
        if (mode.ShowsSnippets)
        {
            tabs.Add(new ShelfTab(ClipScope.Snippets));
        }

        return tabs;
    }

    /// <summary>现在停在哪个标签：筛着一个还在的收藏夹就是它，否则是范围（收藏夹被别的电脑删了时回到范围）。</summary>
    public static ShelfTab Current(ClipScope scope, string? groupId, IReadOnlyList<string> groupIds)
        => groupId is not null && groupIds.Contains(groupId) ? ShelfTab.Group(groupId) : new ShelfTab(scope);

    /// <summary>Shift+Tab、Ctrl+← / Ctrl+→：在标签里前后换（到头绕回去）；不到两个时不动（返回 current）。</summary>
    public static ShelfTab Cycle(IReadOnlyList<ShelfTab> tabs, ShelfTab current, int offset)
    {
        if (tabs.Count < 2)
        {
            return current;
        }

        var index = Math.Max(0, tabs.ToList().IndexOf(current));
        return tabs[((index + offset) % tabs.Count + tabs.Count) % tabs.Count];
    }
}
