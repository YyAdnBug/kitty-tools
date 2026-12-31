// 剪贴板的列表（PLAN-v9-clipboard D1，照 mac ClipboardPanelView 的 ListLayout）：一个 ScrollViewer 里一块 Canvas，
// 按 Core 的 ClipListLayout（前缀和）摆每一项，只实例化可见区上下 320 以内的；选中行下面那块高亮就是透镜的底
// （盖住行头 + 正文 + 元信息），透镜的内容由面板建好交进来；吸顶的分组标题另画在滚动区上面，下一组顶上来时把它推上去。
// 焦点一直在面板的搜索框：这里的东西都不进 Tab 顺序，点击、拖动、右键都转成事件交给面板。
// 换选中（2026-12-12 逐帧对 mac 补）：高亮的位置和高、旧行收起、新行展开、下面的行让位、越界时跟着滚，全在同一条曲线上逐帧走
// （mac：同一个 transaction、同一条曲线；键盘 snap、点选 glide、连发和换列表直接到位）。原来只有高亮的位置在动，行和高亮的高一帧跳到位。
// 图片行（设置「列表里直接显示图片」）展开时行头不是 40：里面的图跟着同一条曲线从 48 长到 108 高（ClipRowView.StepExpansion），透镜接在它下面。
using System.Diagnostics;
using KittyTools.Core;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.System;
using Windows.UI.Core;

namespace KittyTools;

internal sealed partial class ClipListView : Grid
{
    private const double Inset = ClipListLayout.Inset;

    private readonly ScrollViewer _scroll;
    private readonly Canvas _canvas;
    private readonly Border _highlight;
    private readonly Border _stickyHost;
    private readonly Dictionary<int, FrameworkElement> _realized = new();
    private ClipListLayout _layout = new(Array.Empty<long>(), -1, 0);
    private IReadOnlyList<ClipEntry> _items = Array.Empty<ClipEntry>();
    private IReadOnlyList<long> _days = Array.Empty<long>();
    private ClipRowContext _context = new(string.Empty, false, false, false, 1);
    private IReadOnlySet<long>? _checked;
    private bool _newSnippetRow;
    private IReadOnlyList<double>? _rowHeights;
    private int _selected = -1;
    private FrameworkElement? _lens;
    private double _lensHeight;
    /// <summary>高亮露着没有：多选时没有（mac：勾中的行自己铺品牌粉），跟着换选中那条曲线淡出、淡入。</summary>
    private bool _highlighted;

    /// <summary>让出去的旧透镜（0.10 秒淡出，裁在它那一行收回去的高里）和它那一行的下标。</summary>
    private readonly List<(FrameworkElement Lens, int Item)> _leaving = new();

    /// <summary>鼠标在列表可见区里的位置；不在列表上时 null。</summary>
    private Point? _pointer;
    private int _hovered = -1;
    private int _stickySection = -2;
    private int _lastTapped = -1;

    /// <summary>换选中那一段：每一项起步时摆在哪（换之前此刻的位置）、高亮起步的顶和高、曲线、开始的时刻；null = 不在动。</summary>
    private (double[] Tops, double HighlightTop, double HighlightHeight, SpringSpec Spring, long Start)? _slide;

    /// <summary>选中越界时跟着滚的那一段（同一条曲线）。</summary>
    private (SpringSpec Spring, double From, double To, long Start)? _scrollAnimation;

    private bool _ticking;

    public ClipListView()
    {
        _canvas = new Canvas { VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Left };
        _scroll = new ScrollViewer
        {
            Content = _canvas,
            // 不露滚动条（0.1.0 用户反馈），滚轮、方向键照样滚。
            VerticalScrollBarVisibility = ScrollBarVisibility.Hidden,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            HorizontalScrollMode = ScrollMode.Disabled,
            VerticalContentAlignment = VerticalAlignment.Top,
            IsTabStop = false,
        };
        _highlight = new Border
        {
            CornerRadius = new CornerRadius(ClipListLayout.HighlightRadius),
            Background = Theme.Brush("Kitty.Fill.Selected", Windows.UI.Color.FromArgb(0x12, 0, 0, 0)),
            IsHitTestVisible = false,
        };
        Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementVisual(_highlight).Opacity = 0f;
        _canvas.Children.Add(_highlight);
        _stickyHost = new Border
        {
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(Inset, 0, Inset, 0),
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed,
        };
        Children.Add(_scroll);
        Children.Add(_stickyHost);

        _scroll.ViewChanged += (_, _) =>
        {
            Realize();
            UpdateHover();
        };
        // 悬停：整块列表一块追踪，按前缀和换算成哪一行——滚动、行让位时鼠标没动也重算（mac ListHoverTracker）
        _scroll.AddHandler(PointerMovedEvent, new PointerEventHandler((_, args) => Track(args)), true);
        _scroll.AddHandler(PointerEnteredEvent, new PointerEventHandler((_, args) => Track(args)), true);
        _scroll.PointerExited += (_, _) => Untrack();
        _scroll.PointerCanceled += (_, _) => Untrack();
        // 用户自己滚了：不再追选中
        _scroll.AddHandler(PointerWheelChangedEvent, new PointerEventHandler((_, _) => _scrollAnimation = null), true);
        SizeChanged += (_, args) =>
        {
            Clip = new RectangleGeometry { Rect = new Rect(0, 0, args.NewSize.Width, args.NewSize.Height) };
            Realize(force: true);
        };
    }

    /// <summary>单击（带当时的修饰键）。</summary>
    public event Action<int, VirtualKeyModifiers>? ItemTapped;

    /// <summary>双击：传的是第一下点中的那条（透镜收放会让行位移，第二下可能落到别的行上）。</summary>
    public event Action<int>? ItemDoubleTapped;

    public event Action<int, FrameworkElement, Point>? ItemRightTapped;

    public event Action<int, DragStartingEventArgs>? ItemDragStarting;

    public event Action? NewSnippetTapped;

    /// <summary>拖出去放下了：对方收了没有（DropResult）。</summary>
    public event Action<Windows.ApplicationModel.DataTransfer.DataPackageOperation>? ItemDropCompleted;

    public ClipListLayout Layout => _layout;

    public double VerticalOffset => _scroll.VerticalOffset;

    public double ViewportHeight => _scroll.ViewportHeight;

    /// <summary>
    /// 换一批条目（搜索、筛选、增删）：重算前缀和、重建可见区的行。animated（删除、撤销、置顶、收藏、新复制进来的，mac listMotion settle；
    /// 搜索、筛选换列表时不带）：还在的行和分组标题从原来的位置 settle 过去，拿掉的行原地淡出、以左边为心缩到 0.96，
    /// 新插进来的行从上面一行高的地方滑下来、淡入（mac rowTransition）。
    /// </summary>
    public void SetItems(
        IReadOnlyList<ClipEntry> items, IReadOnlyList<long> days, bool newSnippetRow, ClipRowContext context,
        IReadOnlySet<long>? checkedIds, int selected, FrameworkElement? lens, double lensHeight, bool animated = false)
    {
        // 换之前此刻每一条（按条目编号）、每个分组标题（按那一天）、「新建片段」行摆在哪
        var spring = animated ? MotionCurves.Effective(MotionCurve.Settle, Motion.Reduced) : null;
        var hadHighlight = _highlighted;
        var (highlightTop, highlightHeight) = DisplayedHighlight();
        var oldLens = _lens;
        (long Day, long Id)? lensRow = _layout.LensItem >= 0 && _layout.LensItem < _items.Count ? RowKey(_items, _days, _layout.LensItem) : null;
        Dictionary<(long Day, long Id), double>? rowsBefore = null;
        Dictionary<long, double>? headersBefore = null;
        double? newSnippetBefore = null;
        var ghosts = new List<FrameworkElement>();
        var starsBefore = new Dictionary<long, bool>();
        if (spring is not null && _layout.Entries.Count > 0 && XamlRoot is not null)
        {
            rowsBefore = new Dictionary<(long Day, long Id), double>();
            headersBefore = new Dictionary<long, double>();
            for (var index = 0; index < _layout.Entries.Count; index++)
            {
                var entry = _layout.Entries[index];
                switch (entry.Kind)
                {
                    case ClipListEntryKind.Row:
                        rowsBefore[RowKey(_items, _days, entry.Item)] = Displayed(index);
                        break;
                    case ClipListEntryKind.Header:
                        headersBefore[_days[FirstItemOf(entry.Section)]] = Displayed(index);
                        break;
                    default:
                        newSnippetBefore = Displayed(index);
                        break;
                }
            }

            // 拿掉的行：从建好的里摘出来留在画布上，淡出、缩完再拿走。换了分组的（旧条目再复制一次挪进「今天」、置顶）也是拿掉一行、插进一行（mac RowID）
            var kept = Enumerable.Range(0, items.Count).Select(at => RowKey(items, days, at)).ToHashSet();
            foreach (var (index, element) in _realized.ToList())
            {
                if (element is not ClipRowView row)
                {
                    continue;
                }

                var key = RowKey(_items, _days, row.Index);
                if (kept.Contains(key))
                {
                    starsBefore[row.Entry.Id] = row.Starred;
                    continue;
                }

                _realized.Remove(index);
                row.IsHitTestVisible = false;
                if (oldLens is null || key != lensRow)
                {
                    ghosts.Add(row);
                    continue;
                }

                // 展开着的那一行：行头和透镜装进一格，一起缩（mac 整行一个过渡）
                _canvas.Children.Remove(row);
                _canvas.Children.Remove(oldLens);
                oldLens.IsHitTestVisible = false;
                var whole = new StackPanel { IsHitTestVisible = false, Width = RowWidth };
                Canvas.SetLeft(whole, Inset);
                Canvas.SetTop(whole, Inset + Displayed(index));
                whole.Children.Add(row);
                whole.Children.Add(oldLens);
                _canvas.Children.Add(whole);
                ghosts.Add(whole);
                _lens = oldLens = null;
            }
        }

        // 拷一份：面板传进来的是它自己的列表，下一次刷新会原地清空重填，不拷的话下次换列表时「换之前」读到的已经是新的条目
        _items = items.ToArray();
        _days = days;
        // 列表里直接显示图片（PLAN-v26 C2）：图片行没展开时 64 高
        _rowHeights = context.ImageRows && items.Any(item => item.Kind == ClipKind.Image)
            ? items.Select(item => item.Kind == ClipKind.Image ? ClipLens.ImageRow : ClipListLayout.RowHeight).ToArray()
            : null;
        _newSnippetRow = newSnippetRow;
        _context = context;
        _checked = checkedIds;
        _selected = selected;
        foreach (var (gone, _) in _leaving.ToList())
        {
            RemoveLens(gone);
        }

        // 展开着的那一行还在、选中去了别处（撤销删除）：它的透镜在原处淡出；还是那一行的话只是重画，直接换
        var lensMoved = lensRow is not null && (lens is null || selected < 0 || RowKey(items, days, selected) != lensRow);
        var lensAt = spring is not null && oldLens is not null && lensMoved
            ? Enumerable.Range(0, items.Count).FirstOrDefault(at => RowKey(items, days, at) == lensRow, -1)
            : -1;
        SetLensElement(lens, lensHeight, leavesAt: lensAt);
        _layout = new ClipListLayout(days, lens is null ? -1 : selected, lensHeight, newSnippetRow, _rowHeights);
        _slide = null;
        _scrollAnimation = null;
        var inserted = new HashSet<int>();
        if (spring is { } motion && rowsBefore is not null && headersBefore is not null)
        {
            // 每一项从哪儿起步：原来就有的从原来的位置，新的从自己上面一行高的地方（mac .move(edge: .top)）
            var tops = new double[_layout.Entries.Count + 1];
            for (var index = 0; index < _layout.Entries.Count; index++)
            {
                var entry = _layout.Entries[index];
                var target = _layout.Top(index);
                double? from = entry.Kind switch
                {
                    ClipListEntryKind.Row => rowsBefore.TryGetValue(RowKey(items, days, entry.Item), out var row) ? row : null,
                    ClipListEntryKind.Header => headersBefore.TryGetValue(days[FirstItemOf(entry.Section)], out var header) ? header : null,
                    _ => newSnippetBefore,
                };
                if (from is null)
                {
                    inserted.Add(index);
                }

                tops[index] = from ?? target - _layout.Height(index);
            }

            tops[^1] = rowsBefore.Count == 0 ? _layout.TotalHeight : Math.Max(_layout.TotalHeight, tops.Take(tops.Length - 1).DefaultIfEmpty(0).Max());
            _slide = (tops, hadHighlight ? highlightTop : _layout.RowTop(Math.Max(0, selected)),
                hadHighlight ? highlightHeight : _layout.RowHeightOf(Math.Max(0, selected)), motion, 0);
            StartTicking();
        }

        ClearRealized();
        _stickySection = -2;
        _hovered = HoveredItem();
        Realize(force: true);
        ShowHighlight(spring is null ? MotionCurve.Instant : MotionCurve.Settle);
        PlaceHighlight();
        foreach (var index in inserted)
        {
            if (_realized.TryGetValue(index, out var element))
            {
                Motion.SettleIn(element);
                (element as ClipRowView)?.PopIcon();
            }
        }

        if (spring is not null && lens is not null && lensMoved)
        {
            // 新插进来的那一行带着透镜一起淡入；选中挪到原来就有的一行（删掉了选中的）：透镜照换选中那样进来
            if (selected >= 0 && inserted.Contains(_layout.EntryOfItem(selected)))
            {
                Motion.SettleIn(lens);
            }
            else
            {
                Motion.RiseIn(lens, 4, Motion.LensSeconds);
            }
        }

        foreach (var row in _realized.Values.OfType<ClipRowView>())
        {
            if (starsBefore.TryGetValue(row.Entry.Id, out var starred) && starred != row.Starred)
            {
                row.FlipStar();
            }
        }

        foreach (var ghost in ghosts)
        {
            Canvas.SetZIndex(ghost, -1);
            void Shrink() => Motion.ShrinkOut(ghost, 0.96f, () => _canvas.Children.Remove(ghost));
            if (ghost.IsLoaded)
            {
                Shrink();
            }
            else
            {
                ghost.Loaded += (_, _) => Shrink();
            }
        }
    }

    /// <summary>一行的身份：所在分组（那一天、置顶）+ 条目（mac RowID）。</summary>
    private static (long Day, long Id) RowKey(IReadOnlyList<ClipEntry> items, IReadOnlyList<long> days, int item) => (days[item], items[item].Id);

    /// <summary>换选中 / 透镜（↑↓、点选）：只重算前缀和、挪已经建好的行。</summary>
    public void SetSelection(int selected, FrameworkElement? lens, double lensHeight, MotionCurve curve)
    {
        if (_selected >= 0 && _realized.TryGetValue(_layoutEntry(_selected), out var old) && old is ClipRowView oldRow)
        {
            oldRow.SetSelected(false);
        }

        // 起步的位置 = 此刻看到的位置（上一段还没走完时从半路接着走）
        var spring = MotionCurves.Effective(curve, Motion.Reduced);
        double[]? tops = null;
        var (highlightTop, highlightHeight) = DisplayedHighlight();
        if (spring is not null && _selected >= 0 && _selected < _items.Count)
        {
            tops = new double[_layout.Entries.Count + 1];
            for (var index = 0; index < tops.Length; index++)
            {
                tops[index] = Displayed(index);
            }
        }

        // 换了一行（或者进了多选、透镜收起来）：旧透镜在原来那一行里淡出；同一行重画（美化 JSON）直接换
        var lensItem = _layout.LensItem;
        var lensMoved = lensItem != (lens is null ? -1 : selected);
        _selected = selected;
        SetLensElement(lens, lensHeight, leavesAt: spring is not null && lensMoved ? lensItem : -1);
        _layout = new ClipListLayout(_days, lens is null ? -1 : selected, lensHeight, _newSnippetRow, _rowHeights);
        if (!_highlighted && selected >= 0 && selected < _items.Count)
        {
            // 刚从多选里出来：高亮在新的位置上淡进来，不从旧位置滑
            (highlightTop, highlightHeight) = (_layout.RowTop(selected), _layout.RowHeightOf(selected));
        }

        _slide = spring is { } motion && tops is not null && tops.Length == _layout.Entries.Count + 1
            ? (tops, highlightTop, highlightHeight, motion, 0)
            : null;
        if (_slide is not null)
        {
            StartTicking();
        }

        if (_selected >= 0 && _realized.TryGetValue(_layoutEntry(_selected), out var current) && current is ClipRowView currentRow)
        {
            currentRow.SetSelected(true);
        }

        // 图片行：选中的那张长大、原来的那张（连同还在缩回去的）从此刻的大小往回收
        foreach (var element in _realized.Values)
        {
            (element as ClipRowView)?.SetExpanded(IsLensRow(element), animated: _slide is not null);
        }

        Realize(force: true);
        ShowHighlight(curve);
        PlaceHighlight();
        UpdateHover();
        if (lens is not null && lensMoved && curve != MotionCurve.Instant)
        {
            // 透镜换内容：淡入 + 从下面升 4，easeOut 0.16（mac lensTransition）；关了动画效果时当场换
            Motion.RiseIn(lens, 4, Motion.LensSeconds);
        }
    }

    /// <summary>
    /// 多选勾选变了：只改已经建好的行。null = 不在多选状态。curve 是接下来 SetSelection 的那一条（mac 同一个 transaction）；高亮和透镜的去留在那里换。
    /// </summary>
    public void SetChecked(IReadOnlySet<long>? checkedIds, MotionCurve curve = MotionCurve.Instant)
    {
        _checked = checkedIds;
        _context = _context with { Multi = checkedIds is not null };
        foreach (var element in _realized.Values)
        {
            if (element is ClipRowView row)
            {
                row.SetChecked(checkedIds is null ? null : checkedIds.Contains(row.Entry.Id), curve);
            }
        }
    }

    public void SetKeyHints(bool show)
    {
        _context = _context with { ShowsKeyHints = show };
        foreach (var element in _realized.Values)
        {
            (element as ClipRowView)?.SetKeyHint(show);
        }
    }

    /// <summary>
    /// 条目被挡住时滚过去（往上让出吸顶标题，往下留内缩）。curve 同高亮（键盘 snap、点选 glide、连发和换列表直接到位）；
    /// 看不看得见按还在走的那段滚动的终点判断。
    /// </summary>
    public void Reveal(int item, MotionCurve curve = MotionCurve.Instant)
    {
        var viewport = _scroll.ViewportHeight > 0 ? _scroll.ViewportHeight : ActualHeight;
        if (MotionCurves.Effective(curve, Motion.Reduced) is { } spring)
        {
            if (_layout.Reveal(item, _scrollAnimation?.To ?? _scroll.VerticalOffset, viewport) is { } destination)
            {
                // Canvas 刚因为透镜变高：先排一次，滚动区认了新的内容高度再走（不然终点被按旧的高度夹住）
                _scroll.UpdateLayout();
                _scrollAnimation = (spring, _scroll.VerticalOffset, Math.Min(destination, Math.Max(0, _scroll.ScrollableHeight)), 0);
                StartTicking();
            }

            return;
        }

        _scrollAnimation = null;
        if (_layout.Reveal(item, _scroll.VerticalOffset, viewport) is { } target)
        {
            // Canvas 刚因为透镜变高：先排一次，不然 ChangeView 按旧的内容高度夹住，透镜下半截露不出来。
            _scroll.UpdateLayout();
            _scroll.ChangeView(null, target, null, disableAnimation: true);
            Realize(offset: target);
            if (target > _scroll.ScrollableHeight)
            {
                // 滚动区还没认新的内容高度（被夹住了）：等这一轮布局完再滚一次。
                DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
                {
                    if (item < _items.Count && _layout.Reveal(item, _scroll.VerticalOffset, _scroll.ViewportHeight) is { } again)
                    {
                        _scroll.ChangeView(null, again, null, disableAnimation: true);
                        Realize(offset: again);
                    }
                });
            }
        }
    }

    /// <summary>回到最顶上（呼出、搜索、换范围，在 SetItems 之后调）。</summary>
    public void ScrollToTop()
    {
        _scrollAnimation = null;
        Ui.ScrollHome.Reset(_scroll);
        Realize(offset: 0);
    }

    public void ScrollTo(double offset)
    {
        _scrollAnimation = null;
        _scroll.ChangeView(null, offset, null, disableAnimation: true);
        Realize(offset: offset);
    }

    /// <summary>自检（ListTopProbe）：滚动区自己报的位置、画出来的位置（内容相对滚动区往上走了多少）、视口高、内容高。</summary>
    internal (double Offset, double Drawn, double Viewport, double Extent) ScrollState
        => (_scroll.VerticalOffset, -_canvas.TransformToVisual(_scroll).TransformPoint(new Point(0, 0)).Y, _scroll.ViewportHeight, _scroll.ExtentHeight);

    /// <summary>自检：像滚轮那样带惯性滚到 offset。</summary>
    internal void WheelForProbe(double offset) => _scroll.ChangeView(null, offset, null, disableAnimation: false);

    /// <summary>某一条现在建好的行（Ctrl+K 锚点、探针用）；不在可见区附近时 null。</summary>
    public FrameworkElement? RowElement(int item)
        => item >= 0 && item < _items.Count && _realized.TryGetValue(_layout.EntryOfItem(item), out var element) ? element : null;

    private int _layoutEntry(int item) => item >= 0 && item < _items.Count ? _layout.EntryOfItem(item) : -1;

    /// <summary>选中的那一条（行头连着透镜）露出来的那一块，在这个视图的坐标里：放大预览从这里长出来、缩回这里（mac cardFrame）；滚出可见区了是 null。</summary>
    public Rect? SelectedRect()
    {
        if (_selected < 0 || _selected >= _items.Count)
        {
            return null;
        }

        var top = Inset + _layout.RowTop(_selected) - _scroll.VerticalOffset;
        var (from, to) = (Math.Max(0, top), Math.Min(ActualHeight, top + _layout.RowHeightOf(_selected)));
        return to - from < 1 ? null : new Rect(Inset, from, RowWidth, to - from);
    }

    /// <param name="leavesAt">旧透镜在哪一行里淡出（mac removal easeIn 0.10）；-1 = 当场拿掉。</param>
    private void SetLensElement(FrameworkElement? lens, double lensHeight, int leavesAt = -1)
    {
        if (!ReferenceEquals(_lens, lens))
        {
            if (_lens is { } old && leavesAt >= 0)
            {
                old.IsHitTestVisible = false;
                Canvas.SetZIndex(old, 0);
                _leaving.Add((old, leavesAt));
                Motion.FadeAway(old, MotionCurves.FadeOutSeconds, () => RemoveLens(old));
            }
            else if (_lens is not null)
            {
                _canvas.Children.Remove(_lens);
            }

            _lens = lens;
            if (lens is not null)
            {
                Wire(lens, () => _selected, () => RowElement(_selected));
                _canvas.Children.Add(lens);
            }
        }

        _lensHeight = lensHeight;
    }

    /// <summary>淡完了（或者等不及、列表换了）：旧透镜拿掉。</summary>
    private void RemoveLens(FrameworkElement lens)
    {
        _leaving.RemoveAll(item => ReferenceEquals(item.Lens, lens));
        _canvas.Children.Remove(lens);
    }

    private void ClearRealized()
    {
        foreach (var element in _realized.Values)
        {
            _canvas.Children.Remove(element);
        }

        _realized.Clear();
    }

    private double RowWidth => Math.Max(0, (ActualWidth > 0 ? ActualWidth : 720) - 2 * Inset);

    /// <summary>建出可见区附近的项、拿掉远的，按前缀和摆好；顺带更新吸顶标题。</summary>
    private void Realize(bool force = false, double? offset = null)
    {
        var top = offset ?? _scroll.VerticalOffset;
        var viewport = _scroll.ViewportHeight > 0 ? _scroll.ViewportHeight : ActualHeight;
        // 让位的行还没走完时内容高按大的那头算（变矮的话滚动区先夹住、行跳一下）
        _canvas.Height = Math.Max(_layout.TotalHeight, _slide is { } slide ? slide.Tops[^1] : 0) + 2 * Inset;
        _canvas.Width = RowWidth + 2 * Inset;
        var (first, end) = _layout.Window(top, Math.Max(viewport, 1));
        foreach (var index in _realized.Keys.Where(index => index < first || index >= end).ToList())
        {
            _canvas.Children.Remove(_realized[index]);
            _realized.Remove(index);
        }

        var width = RowWidth;
        for (var index = first; index < end; index++)
        {
            if (!_realized.TryGetValue(index, out var element))
            {
                element = Build(index);
                _realized[index] = element;
                _canvas.Children.Add(element);
            }
            else if (!force)
            {
                continue;
            }

            element.Width = width;
            Canvas.SetLeft(element, Inset);
            Canvas.SetTop(element, Inset + Displayed(index));
            if (element is ClipRowView row)
            {
                row.SetSelected(row.Index == _selected);
            }
        }

        PlaceLens();
        _highlight.Width = width;
        UpdateSticky(top);
    }

    /// <summary>
    /// 透镜摆在选中行的行头下面；新行还在展开时只露出展开到的那一截（下面让位的行还没走开，不盖到它们上面）。
    /// </summary>
    private void PlaceLens()
    {
        // 让出去的旧透镜：只露出它那一行还没收回去的那一截
        foreach (var (old, item) in _leaving)
        {
            PlaceUnder(old, item, old.Height);
        }

        if (_lens is not null && _layout.LensItem >= 0)
        {
            PlaceUnder(_lens, _layout.LensItem, _layout.LensHeight - ClipLens.HeadOf(_items[_layout.LensItem].Kind, _context.ImageRows));
            Canvas.SetZIndex(_lens, 1);
        }
    }

    private void PlaceUnder(FrameworkElement lens, int item, double height)
    {
        var entry = _layout.EntryOfItem(item);
        // 行头 40；图片行是上面 8 + 长到 108 高的图，还在长（缩）的那十来帧透镜跟着图的下沿走
        var head = ClipLens.HeadOf(_items[item].Kind, _context.ImageRows);
        var top = Displayed(entry) + (_realized.TryGetValue(entry, out var element) ? element.Height : head);
        lens.Width = RowWidth;
        lens.Height = height;
        Canvas.SetLeft(lens, Inset);
        Canvas.SetTop(lens, Inset + top);
        var shown = _slide is null && item == _layout.LensItem ? height : Math.Clamp(Displayed(entry + 1) - top, 0, height);
        lens.Clip = shown >= height ? null : new RectangleGeometry { Rect = new Rect(0, 0, RowWidth, shown) };
    }

    /// <summary>第 index 项此刻摆在哪（换选中那一段在走时是半路上的位置；index = 项数时是列表的底）。</summary>
    private double Displayed(int index)
    {
        var target = index < _layout.Entries.Count ? _layout.Top(index) : _layout.TotalHeight;
        return _slide is { } slide ? target + (slide.Tops[index] - target) * (1 - SlideProgress(slide.Spring, slide.Start)) : target;
    }

    /// <summary>高亮此刻的顶和高（没有选中时是 0）。</summary>
    private (double Top, double Height) DisplayedHighlight()
    {
        if (_selected < 0 || _selected >= _items.Count)
        {
            return (0, 0);
        }

        var (top, height) = (_layout.RowTop(_selected), _layout.RowHeightOf(_selected));
        if (_slide is not { } slide)
        {
            return (top, height);
        }

        var rest = 1 - SlideProgress(slide.Spring, slide.Start);
        return (top + (slide.HighlightTop - top) * rest, height + (slide.HighlightHeight - height) * rest);
    }

    /// <summary>走到哪了。start 是 0 = 还没画过一帧（曲线从画出来的第一帧算起：换选中到第一帧要几十 ms，从按键算会让前三四成直接跳过）。</summary>
    private static double SlideProgress(SpringSpec spring, long start)
    {
        return start == 0 ? 0 : SpringEase.At(spring, Stopwatch.GetElapsedTime(start).TotalSeconds);
    }

    private void StartTicking()
    {
        if (!_ticking)
        {
            _ticking = true;
            CompositionTarget.Rendering += OnRendering;
        }
    }

    /// <summary>每帧按曲线走一步：让位的行、透镜、高亮、跟着滚（同 LauncherListView.OnRendering）；都走完就不再挂着。</summary>
    private void OnRendering(object? sender, object e)
    {
        var busy = false;
        double? offset = null;
        var now = Stopwatch.GetTimestamp();
        if (_slide is { Start: 0 } fresh)
        {
            _slide = fresh with { Start = now };
        }

        if (_scrollAnimation is { Start: 0 } waiting)
        {
            _scrollAnimation = waiting with { Start = now };
        }

        if (_scrollAnimation is { } scroll)
        {
            var seconds = Stopwatch.GetElapsedTime(scroll.Start).TotalSeconds;
            var done = seconds >= scroll.Spring.SettleSeconds;
            var value = SpringEase.Lerp(scroll.From, scroll.To, scroll.Spring, seconds);
            _scroll.ChangeView(null, value, null, disableAnimation: true);
            offset = value;
            _scrollAnimation = done ? null : scroll;
            busy |= !done;
        }

        if (_slide is { } slide && Stopwatch.GetElapsedTime(slide.Start).TotalSeconds >= slide.Spring.SettleSeconds)
        {
            _slide = null;
        }

        busy |= _slide is not null;
        // 新露出来的行建出来；已经建好的只挪位置（不重设选中、背景）
        Realize(offset: offset);
        var progress = _slide is { } moving ? SlideProgress(moving.Spring, moving.Start) : 1;
        foreach (var (index, element) in _realized)
        {
            Canvas.SetTop(element, Inset + Displayed(index));
            (element as ClipRowView)?.StepExpansion(progress);
        }

        PlaceLens();
        PlaceHighlight();
        if (!busy)
        {
            CompositionTarget.Rendering -= OnRendering;
            _ticking = false;
        }
    }

    private FrameworkElement Build(int index)
    {
        var entry = _layout.Entries[index];
        switch (entry.Kind)
        {
            case ClipListEntryKind.NewSnippet:
            {
                var row = ClipHeaderView.NewSnippetRow();
                row.Tapped += (_, args) =>
                {
                    args.Handled = true;
                    NewSnippetTapped?.Invoke();
                };
                return row;
            }

            case ClipListEntryKind.Header:
            {
                return ClipHeaderView.Create(SectionTitle(entry.Section), _layout.SectionCounts[entry.Section], sticky: false);
            }

            default:
            {
                var item = entry.Item;
                var row = new ClipRowView(_items[item], item, _context) { IsTabStop = false };
                row.SetChecked(_checked is null ? null : _checked.Contains(_items[item].Id), MotionCurve.Instant);
                row.SetSelected(item == _selected);
                row.SetExpanded(item == _layout.LensItem, animated: false);
                row.SetHovered(item == _hovered);
                Wire(row, () => item, () => IsLensRow(row) ? _lens : null);
                return row;
            }
        }
    }

    /// <summary>
    /// 一条上的点、双击、右键、拖、按着变暗：行头和它下面展开的透镜各挂一套（mac 两个在同一个 VStack 里，整块一套）。
    /// item 用到时才问（透镜跟着选中走）；partner 是同一条的另一半，变暗时一起。
    /// </summary>
    private void Wire(FrameworkElement element, Func<int> item, Func<UIElement?> partner)
    {
        element.CanDrag = true;
        element.Tapped += (_, args) =>
        {
            args.Handled = true;
            _lastTapped = item();
            ItemTapped?.Invoke(_lastTapped, Modifiers());
        };
        element.DoubleTapped += (_, args) =>
        {
            args.Handled = true;
            ItemDoubleTapped?.Invoke(_lastTapped >= 0 ? _lastTapped : item());
        };
        element.RightTapped += (_, args) =>
        {
            args.Handled = true;
            ItemRightTapped?.Invoke(item(), element, args.GetPosition(element));
        };
        DimWhilePressed(element, partner);
        element.DragStarting += (_, args) =>
        {
            element.Opacity = 1;
            if (partner() is { } other)
            {
                other.Opacity = 1;
            }

            ItemDragStarting?.Invoke(item(), args);
        };
        element.DropCompleted += (_, args) => ItemDropCompleted?.Invoke(args.DropResult);
    }

    /// <summary>这一行下面展开着透镜（选中、没在多选、没关「选中时原地展开预览」）。</summary>
    private bool IsLensRow(FrameworkElement element) => element is ClipRowView row && row.Index == _layout.LensItem;

    /// <summary>选中行的链接预览取到了：行首图标块换上网站图标（没建好的行下次建时就有）。</summary>
    public void RefreshIcon(int item) => (RowElement(item) as ClipRowView)?.RefreshIcon();

    private int FirstItemOf(int section)
    {
        for (var index = 0; index < _layout.Entries.Count; index++)
        {
            var entry = _layout.Entries[index];
            if (entry.Kind == ClipListEntryKind.Row && entry.Section == section)
            {
                return entry.Item;
            }
        }

        return 0;
    }

    /// <summary>
    /// 高亮 = 透镜的底：选中行的顶、行头 + 透镜的高。换选中那一段在走时摆在半路上（OnRendering 逐帧跟）；正在淡出的留在原处。
    /// </summary>
    private void PlaceHighlight()
    {
        if (!_highlighted)
        {
            return;
        }

        var (top, height) = DisplayedHighlight();
        _highlight.Height = Math.Max(0, height);
        _highlight.Width = RowWidth;
        Canvas.SetLeft(_highlight, Inset);
        Canvas.SetTop(_highlight, Inset + top);
    }

    /// <summary>该不该有高亮：没有选中的、多选时没有；去留跟着换选中那条曲线淡（mac highlight 的 transaction）。</summary>
    private void ShowHighlight(MotionCurve curve)
    {
        var shown = _selected >= 0 && _selected < _items.Count && _checked is null;
        if (shown != _highlighted)
        {
            _highlighted = shown;
            Motion.FadeTo(_highlight, shown ? 1f : 0f, curve);
        }
    }

    private void Track(PointerRoutedEventArgs args)
    {
        // 手指没有悬停
        _pointer = args.Pointer.PointerDeviceType == PointerDeviceType.Touch ? null : args.GetCurrentPoint(this).Position;
        UpdateHover();
    }

    /// <summary>鼠标离开了，或者面板收起了（这时不一定收得到 PointerExited）。</summary>
    public void Untrack()
    {
        _pointer = null;
        UpdateHover();
    }

    /// <summary>鼠标底下是哪一行（按最终的几何，不按让位走到半路的）；没有是 -1。</summary>
    private int HoveredItem() => _pointer is { } point ? _layout.ItemAt(point.Y, _scroll.VerticalOffset) : -1;

    /// <summary>悬停的底换到鼠标现在底下的那一行；选中的那一行自己不出（ClipRowView.ApplyBackground）。</summary>
    private void UpdateHover()
    {
        var hovered = HoveredItem();
        if (hovered == _hovered)
        {
            return;
        }

        (RowElement(_hovered) as ClipRowView)?.SetHovered(false);
        _hovered = hovered;
        (RowElement(hovered) as ClipRowView)?.SetHovered(true);
    }

    private void UpdateSticky(double offset)
    {
        var (section, y) = _layout.Sticky(offset);
        if (section < 0)
        {
            _stickyHost.Visibility = Visibility.Collapsed;
            _stickySection = -1;
            return;
        }

        if (section != _stickySection)
        {
            _stickySection = section;
            _stickyHost.Child = ClipHeaderView.Create(SectionTitle(section), _layout.SectionCounts[section], sticky: true);
        }

        _stickyHost.Visibility = Visibility.Visible;
        _stickyHost.Margin = new Thickness(Inset, Inset + y - offset, Inset, 0);
    }

    /// <summary>
    /// 按着的那一行 / 那张卡变暗 0.75（mac ClipPress，同按钮按住时的观感，PLAN-v39 对齐）；松手、移出去、拖出去之后复原。
    /// partner：跟着一起变暗的另一块（行头和它展开的透镜）。
    /// </summary>
    internal static void DimWhilePressed(UIElement element, Func<UIElement?>? partner = null)
    {
        void Dim(double opacity)
        {
            element.Opacity = opacity;
            if (partner?.Invoke() is { } other)
            {
                other.Opacity = opacity;
            }
        }

        element.PointerPressed += (_, args) =>
        {
            if (args.GetCurrentPoint(element).Properties.IsLeftButtonPressed)
            {
                Dim(0.75);
            }
        };
        void Restore(object sender, PointerRoutedEventArgs args) => Dim(1);
        element.PointerReleased += Restore;
        element.PointerExited += Restore;
        element.PointerCanceled += Restore;
        element.PointerCaptureLost += Restore;
    }

    /// <summary>分组标题：那一天（今天 / 昨天 / 10 月 26 日），置顶的那一组是「置顶」（PLAN-v39，mac clipboard.section.topped）。</summary>
    private string SectionTitle(int section)
    {
        var first = FirstItemOf(section);
        return _days[first] == ClipOrder.ToppedDay
            ? L10n.Id("clipboard.section.topped", "置顶")
            : ClipRowView.DateLabel(_items[first].CopiedAt);
    }

    private static VirtualKeyModifiers Modifiers()
    {
        var modifiers = VirtualKeyModifiers.None;
        if (InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Control).HasFlag(CoreVirtualKeyStates.Down))
        {
            modifiers |= VirtualKeyModifiers.Control;
        }

        if (InputKeyboardSource.GetKeyStateForCurrentThread(VirtualKey.Shift).HasFlag(CoreVirtualKeyStates.Down))
        {
            modifiers |= VirtualKeyModifiers.Shift;
        }

        return modifiers;
    }
}
