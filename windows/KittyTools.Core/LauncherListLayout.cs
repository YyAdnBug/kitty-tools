// 启动器列表的前缀和布局（纯函数，配单测；照 mac LauncherPanelView.offset / span / height）：
// 列表四周内缩 6，分组标题 28 排在它那一组第一行的前面，普通行 40、计算卡 64；路径模式的面包屑那一行固定在列表上面、不跟着滚（pinned）：
// 自己上下各缩 6，下面有东西时一条通栏发丝线（PLAN-v69 第二轮，mac 0eed7e1c pinnedRow）；
// 面板高度 = 搜索线 56（含发丝线）+ 列表（上下内缩 + 28 × 分组数 + 最多 8.5 行）+ 底栏 36，
// 没有结果时一行字 52（空查询什么都没有时连这行字都没有）；Ctrl+K 菜单开着时至少放得下菜单。
namespace KittyTools.Core;

public sealed class LauncherListLayout
{
    public const double Inset = 6;
    public const double GroupHeight = 28;

    /// <summary>固定着的那一行下面的发丝线（mac Hairline 0.5；这边的发丝线都是 1）。</summary>
    public const double PinnedLineHeight = 1;

    /// <summary>有固定着的那一行、下面还有列表时多出来的：它自己的上下内缩和那条线（mac listChrome 的 inset * 2 + 0.5）。</summary>
    public const double PinnedChrome = 2 * Inset + PinnedLineHeight;

    public const double RowHeight = 40;
    public const double CalculationHeight = 64;
    public const double SearchHeight = 56;
    public const double BarHeight = 36;

    /// <summary>没有结果时那一行字（mac rowHeight + 12）。</summary>
    public const double EmptyHeight = RowHeight + 12;

    /// <summary>多露出半行，让人看得出下面还能滚。</summary>
    public const double VisibleRows = 8.5;

    /// <summary>选中高亮、悬停底的圆角（mac Style.Radius.card；PLAN-v41 复查 C7：高亮是自己画的，不受 DWM 的 8 管）。</summary>
    public const double HighlightRadius = 10;

    /// <summary>打不开时搜索线下面那一行红字（mac model.error，PLAN-v41 复查 L23）。</summary>
    public const double ErrorHeight = 28;

    /// <summary>脚本全文 / 全部输出那一页（mac reviewHeight，不含搜索线和底栏；PLAN-v41 复查 MD:74）。</summary>
    public const double PageHeight = 320;

    /// <summary>就地录快捷键那一页（mac hotKeyHeight，不含搜索线和底栏；PLAN-v69）：四周内缩 6 + 那一行 40 + 录制框那一行。</summary>
    public const double HotKeyHeight = 104;

    /// <summary>离上一次改搜索框不到这么久（毫秒）就算打字引起的（mac LauncherModel.typingGap 0.2 s）。</summary>
    public const long TypingGapMs = 200;

    /// <summary>
    /// 这一下的结果是打字引起的：面板高度直接到位、不做动画（mac isTyping，c0771178）。原来「连着打」（两个字隔得近）才直接到位，停一下再打的
    /// 第一个字、慢慢打、输入法上字的每一个字都起一段高度动画，动画的每一帧把整块面板重排一遍，后面打的字要等它。后来才到的结果照常动画。
    /// </summary>
    public static bool IsTyping(long typedAt, long now) => now - typedAt < TypingGapMs;

    private readonly double[] _heights;
    private readonly double[] _tops;
    private readonly HashSet<int> _groupStarts;

    /// <param name="rowHeights">每一行的高（40 / 64）。</param>
    /// <param name="groupRows">每个分组标题排在第几行前面（升序，可以是 0）。</param>
    /// <param name="pinned">前几行固定在列表上面（0 或 1）：不占列表里的位置，行号照旧从它数起。</param>
    public LauncherListLayout(IReadOnlyList<double> rowHeights, IReadOnlyList<int> groupRows, int pinned = 0)
    {
        _heights = rowHeights.ToArray();
        Pinned = Math.Min(pinned, _heights.Length);
        _groupStarts = groupRows.Where(row => row >= 0 && row < _heights.Length).ToHashSet();
        GroupRows = groupRows.Where(row => row >= 0 && row < _heights.Length).Distinct().OrderBy(row => row).ToArray();
        _tops = new double[_heights.Length];
        var y = 0.0;
        for (var row = 0; row < _heights.Length; row++)
        {
            if (_groupStarts.Contains(row))
            {
                y += HeaderHeight(row);
            }

            _tops[row] = y;
            y += row < Pinned ? 0 : _heights[row];
        }

        TotalHeight = y;
    }

    public static double HeightOf(LauncherKind kind) => kind == LauncherKind.Calculation ? CalculationHeight : RowHeight;

    public int Count => _heights.Length;

    /// <summary>前几行固定在列表上面（路径模式的面包屑，0 或 1）。</summary>
    public int Pinned { get; }

    /// <summary>分组标题排在哪几行前面（去重、升序、只留有行的）。</summary>
    public IReadOnlyList<int> GroupRows { get; }

    /// <summary>列表里的行和分组标题叠起来的高（不含四周内缩、不含固定着的）。</summary>
    public double TotalHeight { get; }

    /// <summary>第 row 行的顶（内容坐标，不含内缩）。</summary>
    public double Top(int row) => row >= 0 && row < _tops.Length ? _tops[row] : TotalHeight;

    public double Height(int row) => row >= 0 && row < _heights.Length ? _heights[row] : 0;

    /// <summary>某个分组标题的顶（排在 row 前面的那一个）。</summary>
    public double GroupTop(int row) => Top(row) - HeaderHeight(row);

    public bool StartsGroup(int row) => _groupStarts.Contains(row);

    /// <summary>row 前面那个分组标题多高；没有是 0。</summary>
    public double HeaderHeight(int row) => _groupStarts.Contains(row) ? GroupHeight : 0;

    /// <summary>
    /// 第一条看得见的行（露出一半以上才算，mac firstVisibleRow）：Ctrl+1 对的就是它；固定在列表上面的那一行不编号。offset 是列表滚到哪了。
    /// </summary>
    public int FirstVisible(double offset)
    {
        for (var row = Pinned; row < _heights.Length; row++)
        {
            if (Inset + _tops[row] + _heights[row] / 2 >= offset)
            {
                return row;
            }
        }

        return Pinned;
    }

    /// <summary>
    /// 选中跟随滚动（mac span + ListReveal）：要露出第 row 行（它是一组第一行时连分组标题一起），上下各留一格内缩。
    /// 返回新的滚动位置；已经露全了返回 null。固定着的那一行一直看得见：列表回到顶上（mac span）。
    /// </summary>
    public double? Reveal(int row, double offset, double viewport)
    {
        if (row < 0 || row >= _heights.Length)
        {
            return null;
        }

        if (row < Pinned)
        {
            return offset > 0 ? 0 : null;
        }

        var top = Inset + Top(row) - HeaderHeight(row);
        var bottom = Inset + Top(row) + Height(row);
        double target;
        if (top - Inset < offset)
        {
            target = top - Inset;
        }
        else if (bottom > offset + viewport)
        {
            // 视口放不下这一行（面板还没长高、短列表比视口高一点点）：露出行顶，不为了露底把它的头和分组标题顶出去（R356）
            target = Math.Min(bottom + Inset - viewport, Math.Max(0, top - Inset));
            if (target <= offset)
            {
                return null;
            }
        }
        else
        {
            return null;
        }

        // 离顶不到两倍内缩时直接回到 0，顶上不留一条缝（mac ListReveal.target，PLAN-v69）
        return target < 2 * Inset ? 0 : target;
    }

    /// <summary>
    /// 列表区的高：上下内缩 + 分组标题 + 最多 visibleRows 行（默认 8.5；拖下边定的 6.5–14.5，PLAN-v14 V10），
    /// 多的那半行按下一行的一半算。分组标题、计算卡那种高行照实际高度算，「行」= 第几行。固定着的那一行也算在这几行里。
    /// </summary>
    public static double ListHeight(IReadOnlyList<double> rowHeights, int groups, double visibleRows = VisibleRows, int pinned = 0)
    {
        if (rowHeights.Count == 0)
        {
            return 0;
        }

        var full = (int)Math.Floor(visibleRows);
        var rows = rowHeights.Take(full).Sum();
        if (rowHeights.Count > full && visibleRows > full)
        {
            rows += rowHeights[full] * (visibleRows - full);
        }

        return 2 * Inset + groups * GroupHeight + (pinned > 0 && rowHeights.Count > pinned ? PinnedChrome : 0) + rows;
    }

    /// <summary>
    /// 面板里除了行以外的高度：搜索线、底栏、列表上下内缩、分组标题（mac listChrome）。dividers = 固定着的那一行和列表之间有没有线（面板的
    /// DividerCount，0 或 1）：有就再加它自己的上下内缩和那条线。
    /// </summary>
    public static double ListChrome(int groups, int dividers = 0)
        => SearchHeight + BarHeight + 2 * Inset + groups * GroupHeight + dividers * PinnedChrome;

    /// <summary>拖下边时面板能多高：列表 6.5 到 14.5 行（mac heightRange(for:)）。</summary>
    public static (double Min, double Max) HeightRange(int groups, int dividers = 0)
        => (ListChrome(groups, dividers) + PanelMetrics.MinRows * RowHeight, ListChrome(groups, dividers) + PanelMetrics.MaxRows * RowHeight);

    /// <summary>拖到这么高对应最多几行：按半行吸附，夹在 6.5–14.5 里（mac rows(forHeight:model:)）。</summary>
    public static double RowsFor(double height, int groups, int dividers = 0)
        => PanelMetrics.SnapRows((height - ListChrome(groups, dividers)) / RowHeight);

    /// <summary>
    /// 面板高度（mac height(for:)）：showsEmpty = 有查询却没有结果（显示一行字）；menuHeight = Ctrl+K 菜单的高（没开是 0），
    /// 菜单锚在底栏上方 4、离搜索线至少 8。pinned 是固定在列表上面的几行。
    /// </summary>
    public static double PanelHeight(
        IReadOnlyList<double> rowHeights, int groups, bool showsEmpty, double menuHeight = 0, double visibleRows = VisibleRows, int pinned = 0)
    {
        var height = SearchHeight + BarHeight;
        if (showsEmpty)
        {
            height += EmptyHeight;
        }
        else
        {
            height += ListHeight(rowHeights, groups, visibleRows, pinned);
        }

        if (menuHeight > 0)
        {
            height = Math.Max(height, SearchHeight + 8 + menuHeight + 4 + BarHeight);
        }

        return height;
    }
}
