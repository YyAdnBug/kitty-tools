// 启动器的列表（PLAN-v9-launcher D1，照 mac LauncherPanelView.list + 剪贴板 ClipListView 的做法）：一个 ScrollViewer 里一块 Canvas，
// 按 Core 的 LauncherListLayout（前缀和）摆分组标题和每一行，只建可见区上下 320 以内的行；一块中性高亮按前缀和定位、在行间滑动
// （键盘 Snap、连发和刷新不动画、点选 Glide）。焦点一直在面板的搜索框：这里的东西都不进 Tab 顺序，点击、右键都转成事件交给面板。
// PLAN-v41 复查（mac RevealsSelection / highlight）：选中跟随滚动、40 / 64 两种行之间换选中时高亮的高度，都和高亮滑动同一条曲线
// （逐帧按 Core 的 SpringEase 采样：ScrollViewer 自己的滚动动画不是这条曲线）；换一批结果时直接到位，滚轮一动就不再追。
// 计算卡的结果换了字：旧字淡出、新字淡入（mac contentTransition(.opacity) + snap，行身份按「calculation」认）。
// PLAN-v69（mac 0.12.1）：路径模式的面包屑那一行固定在滚动区上面（_pinned：上下各缩 6、下面有东西时一条通栏发丝线，选中时自己画高亮、和列表里那块
// 之间不滑，mac pinnedRow）；按着的那一行变暗 0.75（mac RowPress）；文件行能拖出去；双击要两下都点在同一项上；
// 移到回收站的行淡掉、下面的顶上来（settle）；拨隐藏项时行尾的眼睛换图。
using System.Diagnostics;
using KittyTools.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.Foundation;
using Windows.UI;

namespace KittyTools;

internal sealed partial class LauncherListView : Grid
{
    private const double Inset = LauncherListLayout.Inset;
    private const double Overscan = 320;

    private readonly ScrollViewer _scroll;
    private readonly Canvas _canvas;
    private readonly Border _highlight;

    /// <summary>固定在滚动区上面的那一行（layout.Pinned）、它自己的高亮和下面那条线。</summary>
    private readonly Canvas _pinned;

    private readonly Border _pinnedHighlight;
    private readonly Border _pinnedLine;
    private readonly Dictionary<int, LauncherRowView> _rows = new();
    private readonly List<FrameworkElement> _headers = new();
    private LauncherListLayout _layout = new(Array.Empty<double>(), Array.Empty<int>());
    private Func<int, LauncherRowView> _build = _ => throw new InvalidOperationException();
    private int _selected = -1;

    /// <summary>换了一批结果时接着算悬停的那一行：系统还没给它发过「移入」，所以也不会发「移出」，指针一动自己核一遍。</summary>
    private LauncherRowView? _keptHover;

    /// <summary>换之前悬停着的那一行（行号、是哪一项）：换完还在原处的那一行接着算；-1 = 没有。</summary>
    private (int Index, string Id) _hoverBefore = (-1, string.Empty);

    /// <summary>上一下点中的那一项：双击要两下都点在它上面（点箭头换了一批结果，第二下落在新的一行上不能把它打开）。</summary>
    private string? _lastTapped;

    /// <summary>视口还没量出来时要露的那一行（量出大小后再露）；-1 = 没有。</summary>
    private int _pendingReveal = -1;
    private bool _shortcutsShown;

    /// <summary>正在走的滚动 / 高亮高度（逐帧采样）：曲线、起点、终点、开始的时刻。</summary>
    private (SpringSpec Spring, double From, double To, long Start)? _scrollAnimation;
    private (SpringSpec Spring, double From, double To, long Start)? _heightAnimation;
    private bool _ticking;

    public LauncherListView()
    {
        _canvas = new Canvas { VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Left };
        _scroll = new ScrollViewer
        {
            Content = _canvas,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            HorizontalScrollMode = ScrollMode.Disabled,
            VerticalContentAlignment = VerticalAlignment.Top,
            IsTabStop = false,
        };
        _highlight = Highlight();
        _canvas.Children.Add(_highlight);
        _pinnedHighlight = Highlight();
        Canvas.SetLeft(_pinnedHighlight, Inset);
        Canvas.SetTop(_pinnedHighlight, Inset);
        _pinned = new Canvas { Visibility = Visibility.Collapsed, Children = { _pinnedHighlight } };
        _pinnedLine = new Border
        {
            Height = LauncherListLayout.PinnedLineHeight,
            Background = Theme.Brush("Kitty.Hairline", Color.FromArgb(20, 0, 0, 0)),
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed,
        };
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        SetRow(_pinnedLine, 1);
        SetRow(_scroll, 2);
        Children.Add(_pinned);
        Children.Add(_pinnedLine);
        Children.Add(_scroll);

        _scroll.ViewChanged += (_, _) => Realize();
        AddHandler(PointerMovedEvent, new PointerEventHandler((_, args) => CheckKeptHover(args)), true);
        PointerExited += (_, _) =>
        {
            _keptHover?.SetHovered(false);
            _keptHover = null;
        };
        // 用户自己滚了：不再追选中（mac RevealsSelection：拖、滚时放弃待滚的目标）
        _scroll.AddHandler(PointerWheelChangedEvent, new Microsoft.UI.Xaml.Input.PointerEventHandler((_, _) => _scrollAnimation = null), true);
        SizeChanged += (_, args) =>
        {
            Clip = new RectangleGeometry { Rect = new Rect(0, 0, args.NewSize.Width, args.NewSize.Height) };
            Realize(force: true);
            if (_pendingReveal >= 0)
            {
                Reveal(_pendingReveal);
            }
        };
    }

    private static Border Highlight() => new()
    {
        // 圆角 10（PLAN-v41 复查 C7，mac Style.Radius.card；面板 16 − 内缩 6 的同心）
        CornerRadius = new CornerRadius(LauncherListLayout.HighlightRadius),
        Background = Theme.Brush("Kitty.Fill.Selected", Color.FromArgb(0x12, 0, 0, 0)),
        IsHitTestVisible = false,
        Visibility = Visibility.Collapsed,
    };

    /// <summary>单击一行（选中）。</summary>
    public event Action<int>? ItemTapped;

    /// <summary>双击：两下都点在这一项上才算，第二下落在别的行上只选中那一行（mac click）。</summary>
    public event Action<string>? ItemDoubleTapped;

    /// <summary>按住一行拖出去、放下了（哪一行、系统的参数；放下的结果）。</summary>
    public event Action<int, DragStartingEventArgs>? ItemDragStarting;

    public event Action<Windows.ApplicationModel.DataTransfer.DataPackageOperation>? ItemDropCompleted;

    public event Action<int, FrameworkElement, Point>? ItemRightTapped;

    public LauncherListLayout Layout => _layout;

    /// <summary>换一批结果：重算前缀和、重建可见区的行。build 按行号建一行；groupTitles 按「排在第几行前面」给分组标题。</summary>
    public void SetItems(
        LauncherListLayout layout, IReadOnlyDictionary<int, string> groupTitles, int selected, Func<int, LauncherRowView> build)
    {
        var oldPath = _rows.TryGetValue(0, out var first) && first.Item.ShowsHidden is not null ? first.Item : null;
        // 计算卡那一行跨按键是同一行（mac rowID「calculation」）：记下旧的结果，新行建好后从它淡变过去
        var oldResult = _rows.Values.FirstOrDefault(row => row.Item.Kind == LauncherKind.Calculation)?.Item.Title;
        // 指针底下那一行也是：换完还在原来的位置、一样高，悬停底接着在，不灭一下再亮（手测 5374）
        var hovered = _rows.Values.FirstOrDefault(row => row.Hovered);
        _hoverBefore = hovered is not null && hovered.Index < layout.Count && _layout.Pinned == layout.Pinned
                       && layout.Top(hovered.Index) == _layout.Top(hovered.Index) && layout.Height(hovered.Index) == _layout.Height(hovered.Index)
            ? (hovered.Index, hovered.Item.Id)
            : (-1, string.Empty);
        _layout = layout;
        _build = build;
        _selected = selected;
        foreach (var row in _rows.Values)
        {
            Detach(row);
        }

        _rows.Clear();
        _pinned.Height = 2 * Inset + Enumerable.Range(0, layout.Pinned).Sum(layout.Height);
        _pinned.Visibility = layout.Pinned > 0 ? Visibility.Visible : Visibility.Collapsed;
        _pinnedLine.Visibility = layout.Pinned > 0 && layout.Count > layout.Pinned ? Visibility.Visible : Visibility.Collapsed;
        foreach (var header in _headers)
        {
            _canvas.Children.Remove(header);
        }

        _headers.Clear();
        foreach (var groupRow in layout.GroupRows)
        {
            if (!groupTitles.TryGetValue(groupRow, out var title))
            {
                continue;
            }

            var header = Header(title);
            Canvas.SetTop(header, Inset + layout.GroupTop(groupRow));
            Canvas.SetLeft(header, Inset);
            _headers.Add(header);
            _canvas.Children.Add(header);
        }

        Realize(force: true);
        _hoverBefore = (-1, string.Empty);
        MoveHighlight(MotionCurve.Instant);
        if (oldResult is not null)
        {
            foreach (var row in _rows.Values.Where(row => row.Item.Kind == LauncherKind.Calculation && row.Item.Title != oldResult))
            {
                row.FadeResultFrom(oldResult);
            }
        }

        if (oldPath is not null && _rows.TryGetValue(0, out var path) && path.Item.Id == oldPath.Id)
        {
            path.SwapEyeFrom(oldPath);
        }
    }

    /// <summary>有几行要拿掉（移到回收站）之前记下的：建好的行各在哪、要拿掉的是哪几项。</summary>
    private (Dictionary<string, (double Top, LauncherRowView View)> Rows, IReadOnlySet<string> Removed)? _removing;

    public void BeginRemoving(IReadOnlySet<string> removed)
        => _removing = (_rows.Values.Where(row => row.Index >= _layout.Pinned).GroupBy(row => row.Item.Id)
            .ToDictionary(group => group.Key, group => (_layout.Top(group.First().Index), group.First())), removed);

    /// <summary>
    /// 换上了拿掉之后的列表：拿掉的那几行在原处淡掉，下面的从原来的位置顶上来，都是 settle（mac withAnimation(settle) 里删行）。
    /// 关了系统动画时只淡不挪。
    /// </summary>
    public void EndRemoving()
    {
        if (_removing is not { } removing)
        {
            return;
        }

        _removing = null;
        var (before, removed) = removing;
        foreach (var id in removed)
        {
            if (!before.TryGetValue(id, out var gone))
            {
                continue;
            }

            var ghost = gone.View;
            ghost.IsHitTestVisible = false;
            Canvas.SetTop(ghost, Inset + gone.Top);
            _canvas.Children.Add(ghost);
            Motion.Crossfade(ghost, show: false, fromZero: false, animate: true, () => _canvas.Children.Remove(ghost));
        }

        foreach (var (index, row) in _rows)
        {
            if (before.TryGetValue(row.Item.Id, out var old))
            {
                Motion.SlideFrom(row, 0, old.Top - _layout.Top(index), MotionCurve.Settle);
            }
        }

        // 分组标题跟着它下面那一行挪
        for (var index = 0; index < _headers.Count && index < _layout.GroupRows.Count; index++)
        {
            var below = _layout.GroupRows[index];
            if (_rows.TryGetValue(below, out var row) && before.TryGetValue(row.Item.Id, out var old))
            {
                Motion.SlideFrom(_headers[index], 0, old.Top - _layout.Top(below), MotionCurve.Settle);
            }
        }
    }

    /// <summary>路径模式点了一截、箭头：第二下落在哪一行都不算双击。</summary>
    public void ForgetTap() => _lastTapped = null;

    /// <summary>拖起来了、面板收了：各行去掉悬停底（拖着的时候系统不发「移出」，不清的话底色会留在那一行）。</summary>
    public void ResetHover()
    {
        _keptHover = null;
        foreach (var row in _rows.Values)
        {
            row.SetHovered(false);
        }
    }

    /// <summary>指针动了：接着算悬停的那一行其实不在指针底下了（一步跳到了别处），把它的悬停底收掉。</summary>
    private void CheckKeptHover(PointerRoutedEventArgs args)
    {
        if (_keptHover is not { } kept)
        {
            return;
        }

        var at = args.GetCurrentPoint(kept).Position;
        if (kept.Parent is null || at.X < 0 || at.Y < 0 || at.X >= kept.ActualWidth || at.Y >= kept.ActualHeight)
        {
            _keptHover = null;
            kept.SetHovered(false);
        }
    }

    /// <summary>换选中（↑↓、点选）：挪高亮、改行的选中状态。</summary>
    public void SetSelection(int selected, MotionCurve curve)
    {
        if (_rows.TryGetValue(_selected, out var old))
        {
            old.SetSelected(false);
        }

        _selected = selected;
        if (_rows.TryGetValue(selected, out var row))
        {
            row.SetSelected(true);
        }

        MoveHighlight(curve);
    }

    /// <summary>
    /// 选中跟随滚动：要露出第 row 行（是一组第一行时连分组标题一起）。curve 同高亮（键盘 Snap、点选 Glide、连发和换结果 Instant）；
    /// 看不看得见按还在走的那段滚动的终点判断（mac Viewport.destination）。
    /// </summary>
    public void Reveal(int row, MotionCurve curve = MotionCurve.Instant)
    {
        var viewport = _scroll.ViewportHeight > 0 ? _scroll.ViewportHeight : ActualHeight;
        // 列表刚从收起变出来（第一次打字）、面板还没长高时视口是 0：这时算会滚掉第一行，等量出大小再露。
        if (row >= 0 && row < _layout.Count && viewport < _layout.Height(row) + 2 * Inset)
        {
            _pendingReveal = row;
            return;
        }

        _pendingReveal = -1;
        var destination = _scrollAnimation?.To ?? _scroll.VerticalOffset;
        if (_layout.Reveal(row, destination, viewport) is not { } target)
        {
            return;
        }

        if (MotionCurves.Effective(curve, Motion.Reduced) is not { } spring)
        {
            ScrollNow(target);
            return;
        }

        _scrollAnimation = (spring, _scroll.VerticalOffset, target, Stopwatch.GetTimestamp());
        StartTicking();
    }

    /// <summary>回到最顶上（呼出、打字换了一批结果，在 SetItems 之后调）。</summary>
    public void ScrollToTop()
    {
        _scrollAnimation = null;
        _pendingReveal = -1;
        Ui.ScrollHome.Reset(_scroll);
        Realize(offset: 0);
    }

    /// <summary>自检（ListTopProbe）：滚动区自己报的位置、画出来的位置（内容相对滚动区往上走了多少）、视口高、内容高。</summary>
    internal (double Offset, double Drawn, double Viewport, double Extent) ScrollState
        => (_scroll.VerticalOffset, -_canvas.TransformToVisual(_scroll).TransformPoint(new Point(0, 0)).Y, _scroll.ViewportHeight, _scroll.ExtentHeight);

    /// <summary>自检：像滚轮那样带惯性滚到 offset。</summary>
    internal void WheelForProbe(double offset) => _scroll.ChangeView(null, offset, null, disableAnimation: false);

    /// <summary>自检（MotionScreenProbe.Launch）：当成指针停在第 index 行上。</summary>
    internal void HoverForProbe(int index) => RowAt(index)?.SetHovered(true);

    private void ScrollNow(double offset)
    {
        _scrollAnimation = null;
        _scroll.UpdateLayout();
        _scroll.ChangeView(null, offset, null, disableAnimation: true);
        Realize(offset: offset);
    }

    private void StartTicking()
    {
        if (!_ticking)
        {
            _ticking = true;
            CompositionTarget.Rendering += OnRendering;
        }
    }

    /// <summary>每帧按曲线走一步滚动位置、高亮高度；都走完就不再挂着。</summary>
    private void OnRendering(object? sender, object e)
    {
        var busy = false;
        if (_scrollAnimation is { } scroll)
        {
            var (value, done) = Step(scroll);
            _scroll.ChangeView(null, value, null, disableAnimation: true);
            Realize(offset: value);
            _scrollAnimation = done ? null : scroll;
            busy |= !done;
        }

        if (_heightAnimation is { } height)
        {
            var (value, done) = Step(height);
            _highlight.Height = Math.Max(0, value);
            _heightAnimation = done ? null : height;
            busy |= !done;
        }

        if (!busy)
        {
            CompositionTarget.Rendering -= OnRendering;
            _ticking = false;
        }
    }

    private static (double Value, bool Done) Step((SpringSpec Spring, double From, double To, long Start) animation)
    {
        var seconds = Stopwatch.GetElapsedTime(animation.Start).TotalSeconds;
        return (SpringEase.Lerp(animation.From, animation.To, animation.Spring, seconds), seconds >= animation.Spring.SettleSeconds);
    }

    /// <summary>某一行现在建好的视图（换副标题、键帽用）；不在可见区附近时 null。</summary>
    public LauncherRowView? RowAt(int row) => _rows.TryGetValue(row, out var view) ? view : null;

    /// <summary>按住 Ctrl 150 ms：看得见的前九行的种类换成键帽（从看得见的第一行数起，PLAN-v26 L6）；之后建出来的行跟着。</summary>
    public void SetShortcutsShown(bool shown)
    {
        _shortcutsShown = shown;
        _shortcutBase = FirstVisible;
        foreach (var row in _rows.Values)
        {
            row.SetShortcutShown(shown, row.Index - _shortcutBase);
        }
    }

    /// <summary>键帽从哪一行编起；按着 Ctrl 时列表滚了，编号跟着看得见的第一行重排（Ctrl+数字按的就是它，mac shortcutBase）。</summary>
    private int _shortcutBase;

    /// <summary>看得见的第一行（露出一半以上算，固定着的不编号）：Ctrl+1–9 从它数起。</summary>
    public int FirstVisible => _layout.FirstVisible(_scroll.VerticalOffset);

    private double RowWidth => Math.Max(0, (ActualWidth > 0 ? ActualWidth : 720) - 2 * Inset);

    /// <summary>建出可见区附近的行、拿掉远的，按前缀和摆好。</summary>
    private void Realize(bool force = false, double? offset = null)
    {
        var top = offset ?? _scroll.VerticalOffset;
        var viewport = Math.Max(_scroll.ViewportHeight > 0 ? _scroll.ViewportHeight : ActualHeight, 1);
        var width = RowWidth;
        _canvas.Height = _layout.TotalHeight + 2 * Inset;
        _canvas.Width = width + 2 * Inset;
        var from = top - Inset - Overscan;
        var to = top - Inset + viewport + Overscan;
        foreach (var index in _rows.Keys.Where(index => index >= _layout.Pinned &&
                                                              (_layout.Top(index) + _layout.Height(index) < from || _layout.Top(index) > to)).ToList())
        {
            Detach(_rows[index]);
            _rows.Remove(index);
        }

        for (var index = 0; index < _layout.Count; index++)
        {
            var pinned = index < _layout.Pinned;
            var rowTop = _layout.Top(index);
            if (!pinned && (rowTop + _layout.Height(index) < from || rowTop > to))
            {
                continue;
            }

            if (!_rows.TryGetValue(index, out var row))
            {
                row = _build(index);
                Hook(row);
                // 滚下去过的时候只认同一项：换成别的结果会滚回顶上，指针底下就不是它了
                if (index == _hoverBefore.Index && (top < 0.5 || pinned || row.Item.Id == _hoverBefore.Id))
                {
                    row.KeepHovered(index == _selected);
                    _keptHover = row;
                }

                row.SetSelected(index == _selected);
                _rows[index] = row;
                (pinned ? _pinned : _canvas).Children.Add(row);
                if (_shortcutsShown)
                {
                    // 放进列表以后再露键帽：还没进可视树时那一下淡入要等到 Loaded，中间松开 Ctrl 的话，它会把收掉的键帽又放出来
                    row.SetShortcutShown(true, index - _shortcutBase, animate: false);
                }
            }
            else if (!force)
            {
                continue;
            }

            row.Width = width;
            Canvas.SetLeft(row, Inset);
            Canvas.SetTop(row, Inset + rowTop);
        }

        foreach (var header in _headers)
        {
            header.Width = width;
        }

        _highlight.Width = width;
        _pinnedHighlight.Width = width;
        if (_shortcutsShown && _shortcutBase != FirstVisible)
        {
            SetShortcutsShown(true);
        }
    }

    /// <summary>从它在的那块（滚动区、固定着的那一块）里拿掉。</summary>
    private static void Detach(LauncherRowView row) => (row.Parent as Panel)?.Children.Remove(row);

    private void Hook(LauncherRowView row)
    {
        var index = row.Index;
        row.PointerEntered += (_, _) => row.SetHovered(true);
        row.PointerExited += (_, _) => row.SetHovered(false);
        row.PointerCanceled += (_, _) => row.SetHovered(false);
        row.Tapped += (_, args) =>
        {
            args.Handled = true;
            _lastTapped = row.Item.Id;
            ItemTapped?.Invoke(index);
        };
        row.DoubleTapped += (_, args) =>
        {
            args.Handled = true;
            if (_lastTapped == row.Item.Id)
            {
                ItemDoubleTapped?.Invoke(row.Item.Id);
            }
            else
            {
                _lastTapped = row.Item.Id;
                ItemTapped?.Invoke(index);
            }
        };
        ClipListView.DimWhilePressed(row);
        row.DragStarting += (_, args) =>
        {
            row.Opacity = 1;
            ItemDragStarting?.Invoke(index, args);
            ResetHover();
        };
        row.DropCompleted += (_, args) =>
        {
            row.Opacity = 1;
            ItemDropCompleted?.Invoke(args.DropResult);
        };
        row.RightTapped += (_, args) =>
        {
            args.Handled = true;
            ItemRightTapped?.Invoke(index, row, args.GetPosition(row));
        };
    }

    private void MoveHighlight(MotionCurve curve)
    {
        var pinned = _selected >= 0 && _selected < _layout.Pinned;
        _pinnedHighlight.Visibility = pinned ? Visibility.Visible : Visibility.Collapsed;
        if (pinned)
        {
            _pinnedHighlight.Width = RowWidth;
            _pinnedHighlight.Height = _layout.Height(_selected);
        }

        if (pinned || _selected < 0 || _selected >= _layout.Count)
        {
            _highlight.Visibility = Visibility.Collapsed;
            return;
        }

        // 刚从固定着的那一行过来：直接出在那一行，不从上一次的位置滑过来
        curve = _highlight.Visibility == Visibility.Visible ? curve : MotionCurve.Instant;

        // 40 / 64 两种行之间换选中：高度和位置同一条曲线（mac highlight 的 .frame(height:) 跟着 selectionMotion）
        var height = _layout.Height(_selected);
        var spring = MotionCurves.Effective(curve, Motion.Reduced);
        var from = _heightAnimation?.To ?? _highlight.Height;
        if (spring is { } heightSpring && _highlight.Visibility == Visibility.Visible && !double.IsNaN(from) && Math.Abs(from - height) > 0.5)
        {
            _heightAnimation = (heightSpring, _highlight.Height, height, Stopwatch.GetTimestamp());
            StartTicking();
        }
        else
        {
            _heightAnimation = null;
            _highlight.Height = height;
        }

        _highlight.Width = RowWidth;
        _highlight.Visibility = Visibility.Visible;
        Canvas.SetLeft(_highlight, Inset);
        Motion.SlideTo(_highlight, 0, Inset + _layout.Top(_selected), Motion.Reduced ? MotionCurve.Instant : curve);
    }

    /// <summary>分组标题（mac groupHeader）：28 高，12 semibold tertiary，缩进 10 = 行内边距，贴底留 2。</summary>
    private static FrameworkElement Header(string title)
    {
        var text = new TextBlock
        {
            Text = title,
            FontSize = Theme.FontSize("Kitty.FontSize.GroupHeader"),
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = Theme.TertiaryText(),
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(10, 0, 0, 2),
        };
        var host = new Grid { Height = LauncherListLayout.GroupHeight, IsHitTestVisible = false };
        host.Children.Add(text);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetHeadingLevel(host, Microsoft.UI.Xaml.Automation.Peers.AutomationHeadingLevel.Level2);
        Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(host, title);
        return host;
    }
}
