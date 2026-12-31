// 启动器的列表（PLAN-v9-launcher D1，照 mac LauncherPanelView.list + 剪贴板 ClipListView 的做法）：一个 ScrollViewer 里一块 Canvas，
// 按 Core 的 LauncherListLayout（前缀和）摆分组标题和每一行，只建可见区上下 320 以内的行；一块中性高亮按前缀和定位、在行间滑动
// （键盘 Snap、连发和刷新不动画、点选 Glide）。焦点一直在面板的搜索框：这里的东西都不进 Tab 顺序，点击、右键都转成事件交给面板。
// PLAN-v41 复查（mac RevealsSelection / highlight）：选中跟随滚动、40 / 64 两种行之间换选中时高亮的高度，都和高亮滑动同一条曲线
// （逐帧按 Core 的 SpringEase 采样：ScrollViewer 自己的滚动动画不是这条曲线）；换一批结果时直接到位，滚轮一动就不再追。
// 计算卡的结果换了字：旧字淡出、新字淡入（mac contentTransition(.opacity) + snap，行身份按「calculation」认）。
using System.Diagnostics;
using KittyTools.Core;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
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
    private readonly Dictionary<int, LauncherRowView> _rows = new();
    private readonly List<FrameworkElement> _headers = new();
    private LauncherListLayout _layout = new(Array.Empty<double>(), Array.Empty<int>());
    private Func<int, LauncherRowView> _build = _ => throw new InvalidOperationException();
    private int _selected = -1;
    private int _lastTapped = -1;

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
        _highlight = new Border
        {
            // 圆角 10（PLAN-v41 复查 C7，mac Style.Radius.card；面板 16 − 内缩 6 的同心）
            CornerRadius = new CornerRadius(LauncherListLayout.HighlightRadius),
            Background = Theme.Brush("Kitty.Fill.Selected", Color.FromArgb(0x12, 0, 0, 0)),
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed,
        };
        _canvas.Children.Add(_highlight);
        Children.Add(_scroll);

        _scroll.ViewChanged += (_, _) => Realize();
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

    /// <summary>单击一行（选中）。</summary>
    public event Action<int>? ItemTapped;

    /// <summary>双击：传的是第一下点中的那一行。</summary>
    public event Action<int>? ItemDoubleTapped;

    public event Action<int, FrameworkElement, Point>? ItemRightTapped;

    public LauncherListLayout Layout => _layout;

    /// <summary>换一批结果：重算前缀和、重建可见区的行。build 按行号建一行；groupTitles 按「排在第几行前面」给分组标题。</summary>
    public void SetItems(
        LauncherListLayout layout, IReadOnlyDictionary<int, string> groupTitles, int selected, Func<int, LauncherRowView> build)
    {
        // 计算卡那一行跨按键是同一行（mac rowID「calculation」）：记下旧的结果，新行建好后从它淡变过去
        var oldResult = _rows.Values.FirstOrDefault(row => row.Item.Kind == LauncherKind.Calculation)?.Item.Title;
        _layout = layout;
        _build = build;
        _selected = selected;
        foreach (var row in _rows.Values)
        {
            _canvas.Children.Remove(row);
        }

        _rows.Clear();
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
        MoveHighlight(MotionCurve.Instant);
        if (oldResult is not null)
        {
            foreach (var row in _rows.Values.Where(row => row.Item.Kind == LauncherKind.Calculation && row.Item.Title != oldResult))
            {
                row.FadeResultFrom(oldResult);
            }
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

    /// <summary>每帧按曲线走一步滚动位置、高亮高度（同 OverlayWindow.StepHeight 的做法）；都走完就不再挂着。</summary>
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
        var t = Stopwatch.GetElapsedTime(animation.Start).TotalSeconds / Math.Max(0.001, animation.Spring.Duration);
        return t >= 1
            ? (animation.To, true)
            : (animation.From + (animation.To - animation.From) * SpringEase.Progress(t, animation.Spring.Bounce), false);
    }

    /// <summary>某一行现在建好的视图（换副标题、键帽用）；不在可见区附近时 null。</summary>
    public LauncherRowView? RowAt(int row) => _rows.TryGetValue(row, out var view) ? view : null;

    /// <summary>按住 Ctrl 150 ms：看得见的前九行的种类换成键帽（从看得见的第一行数起，PLAN-v26 L6）；之后建出来的行跟着。</summary>
    public void SetShortcutsShown(bool shown)
    {
        _shortcutsShown = shown;
        var first = FirstVisible;
        foreach (var row in _rows.Values)
        {
            row.SetShortcutShown(shown, row.Index - first);
        }
    }

    /// <summary>看得见的第一行（露出一半以上算）：Ctrl+1–9 从它数起。</summary>
    public int FirstVisible
    {
        get
        {
            var top = _scroll.VerticalOffset - Inset;
            for (var index = 0; index < _layout.Count; index++)
            {
                if (_layout.Top(index) + _layout.Height(index) / 2 >= top)
                {
                    return index;
                }
            }

            return 0;
        }
    }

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
        foreach (var index in _rows.Keys.Where(index => _layout.Top(index) + _layout.Height(index) < from || _layout.Top(index) > to).ToList())
        {
            _canvas.Children.Remove(_rows[index]);
            _rows.Remove(index);
        }

        for (var index = 0; index < _layout.Count; index++)
        {
            var rowTop = _layout.Top(index);
            if (rowTop + _layout.Height(index) < from || rowTop > to)
            {
                continue;
            }

            if (!_rows.TryGetValue(index, out var row))
            {
                row = _build(index);
                Hook(row);
                row.SetSelected(index == _selected);
                _rows[index] = row;
                _canvas.Children.Add(row);
                if (_shortcutsShown)
                {
                    // 放进列表以后再露键帽：还没进可视树时那一下淡入要等到 Loaded，中间松开 Ctrl 的话，它会把收掉的键帽又放出来
                    row.SetShortcutShown(true, index - FirstVisible);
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
    }

    private void Hook(LauncherRowView row)
    {
        var index = row.Index;
        row.PointerEntered += (_, _) => row.SetHovered(true);
        row.PointerExited += (_, _) => row.SetHovered(false);
        row.PointerCanceled += (_, _) => row.SetHovered(false);
        row.Tapped += (_, args) =>
        {
            args.Handled = true;
            _lastTapped = index;
            ItemTapped?.Invoke(index);
        };
        row.DoubleTapped += (_, args) =>
        {
            args.Handled = true;
            ItemDoubleTapped?.Invoke(_lastTapped >= 0 ? _lastTapped : index);
        };
        row.RightTapped += (_, args) =>
        {
            args.Handled = true;
            ItemRightTapped?.Invoke(index, row, args.GetPosition(row));
        };
    }

    private void MoveHighlight(MotionCurve curve)
    {
        if (_selected < 0 || _selected >= _layout.Count)
        {
            _highlight.Visibility = Visibility.Collapsed;
            return;
        }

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
