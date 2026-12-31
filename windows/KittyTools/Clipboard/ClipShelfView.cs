// 剪贴板卡片样式（PLAN-v39，mac issue #88 ClipShelfStrip）下面那一排卡：一个横向 ScrollViewer 里一块 Canvas，卡等宽，第 i 张就在
// Core ClipShelfLayout.X(i, topped)（置顶的那几张之后隔一道竖线），只建可见区前后各多 2 张；竖着拨鼠标滚轮也横着走（普通鼠标没有左右滚）。
// 选中的卡出了可见区时跟着滚（RevealTarget）。焦点一直在面板的搜索框：点、双击、右键、拖出去都转成事件交给面板（同 ClipListView）。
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

internal sealed partial class ClipShelfView : Grid
{
    private readonly ScrollViewer _scroll;
    private readonly Canvas _canvas;
    private readonly Border _divider;
    private readonly Dictionary<int, ClipCardView> _realized = new();
    private IReadOnlyList<ClipEntry> _items = Array.Empty<ClipEntry>();
    private ClipRowContext _context = new(string.Empty, false, false, false, 1);
    private IReadOnlySet<long>? _checked;
    private int _topped;
    private int _selected = -1;
    private int _lastTapped = -1;

    /// <summary>滚到选中的那张：从哪到哪、哪条弹簧、什么时候开始（0 = 下一帧才算起）。</summary>
    private (double From, double To, SpringSpec Spring, long Start)? _scrollAnimation;
    private bool _ticking;

    public ClipShelfView()
    {
        Height = ClipShelfLayout.CardHeight + 2 * ClipShelfLayout.StripPadding;
        VerticalAlignment = VerticalAlignment.Bottom;
        _canvas = new Canvas
        {
            Height = Height,
            HorizontalAlignment = HorizontalAlignment.Left,
            // 透明的底才接得住滚轮（卡之间的缝里拨也要走）
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
        };
        _divider = new Border
        {
            Width = 1,
            Height = ClipShelfLayout.CardHeight - 40,
            Background = Theme.Brush("Kitty.Hairline", Windows.UI.Color.FromArgb(20, 0, 0, 0)),
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed,
        };
        _canvas.Children.Add(_divider);
        _scroll = new ScrollViewer
        {
            Content = _canvas,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            HorizontalScrollMode = ScrollMode.Enabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollMode = ScrollMode.Disabled,
            IsTabStop = false,
        };
        Children.Add(_scroll);
        _scroll.ViewChanged += (_, _) => Realize();
        SizeChanged += (_, _) => Realize(force: true);
        // 竖着拨滚轮 = 横着走（往下拨往右，mac ShelfScroll）；本来就是横向的（触控板左右划、Shift + 滚轮）交给 ScrollViewer
        AddHandler(PointerWheelChangedEvent, new PointerEventHandler(OnWheel), handledEventsToo: true);
    }

    public event Action<int, VirtualKeyModifiers>? ItemTapped;

    public event Action<int>? ItemDoubleTapped;

    public event Action<int, FrameworkElement, Point>? ItemRightTapped;

    public event Action<int, DragStartingEventArgs>? ItemDragStarting;

    public event Action<Windows.ApplicationModel.DataTransfer.DataPackageOperation>? ItemDropCompleted;

    /// <summary>换一批条目（搜索、筛选、换标签、增删）：重建可见区的卡。topped = 开头几张是置顶的。</summary>
    public void SetItems(IReadOnlyList<ClipEntry> items, int topped, ClipRowContext context, IReadOnlySet<long>? checkedIds, int selected)
    {
        _scrollAnimation = null;
        _items = items;
        _topped = topped;
        _context = context;
        _checked = checkedIds;
        _selected = selected;
        foreach (var card in _realized.Values)
        {
            _canvas.Children.Remove(card);
        }

        _realized.Clear();
        _canvas.Width = Math.Max(ClipShelfLayout.ContentWidth(items.Count, topped), ViewportWidth);
        var showsDivider = topped > 0 && topped < items.Count;
        _divider.Visibility = showsDivider ? Visibility.Visible : Visibility.Collapsed;
        if (showsDivider)
        {
            Canvas.SetLeft(_divider, ClipShelfLayout.X(topped, topped) - ClipShelfLayout.Gap / 2 - ClipShelfLayout.Divider / 2);
            Canvas.SetTop(_divider, ClipShelfLayout.StripPadding + 20);
        }

        Realize(force: true);
    }

    /// <summary>换选中（←→、点选）：只改新旧两张，出了可见区就滚过去。</summary>
    public void SetSelection(int selected, MotionCurve curve)
    {
        if (_selected != selected && _realized.TryGetValue(_selected, out var old))
        {
            old.SetSelected(false);
        }

        _selected = selected;
        if (_realized.TryGetValue(selected, out var current))
        {
            current.SetSelected(true);
        }

        Reveal(selected, curve);
    }

    public void SetChecked(IReadOnlySet<long>? checkedIds)
    {
        _checked = checkedIds;
        _context = _context with { Multi = checkedIds is not null };
        foreach (var card in _realized.Values)
        {
            card.SetChecked(checkedIds is null ? null : checkedIds.Contains(card.Entry.Id));
        }
    }

    public void SetKeyHints(bool show)
    {
        _context = _context with { ShowsKeyHints = show };
        foreach (var card in _realized.Values)
        {
            card.SetKeyHint(show);
        }
    }

    /// <summary>选中的卡挡住了就滚到贴边（mac revealTarget）：键盘 / 点选带动画，连发、换列表、跳到头尾不带。</summary>
    public void Reveal(int index, MotionCurve curve = MotionCurve.Instant)
    {
        if (index < 0 || index >= _items.Count ||
            ClipShelfLayout.RevealTarget(index, _topped, _scroll.HorizontalOffset, ViewportWidth) is not { } target)
        {
            return;
        }

        _scroll.UpdateLayout();
        if (MotionCurves.Effective(curve, Motion.Reduced) is { } spring && XamlRoot is not null)
        {
            // 走那条曲线（系统自带的滚动动画不是弹簧）：半路又换了一张就从眼下的地方接着走
            _scrollAnimation = (_scroll.HorizontalOffset, target, spring, 0);
            if (!_ticking)
            {
                _ticking = true;
                CompositionTarget.Rendering += OnRendering;
            }

            return;
        }

        _scrollAnimation = null;
        _scroll.ChangeView(target, null, null, disableAnimation: true);
        Realize(offset: target);
    }

    /// <summary>每帧往选中的那张滚一步（同 ClipListView.OnRendering）；到了、或者用户自己拨了滚轮，就不再挂着。</summary>
    private void OnRendering(object? sender, object e)
    {
        if (_scrollAnimation is { } scroll)
        {
            var now = Stopwatch.GetTimestamp();
            if (scroll.Start == 0)
            {
                scroll = scroll with { Start = now };
            }

            var seconds = Stopwatch.GetElapsedTime(scroll.Start, now).TotalSeconds;
            var value = SpringEase.Lerp(scroll.From, scroll.To, scroll.Spring, seconds);
            _scroll.ChangeView(value, null, null, disableAnimation: true);
            Realize(offset: value);
            _scrollAnimation = seconds >= scroll.Spring.SettleSeconds ? null : scroll;
        }

        if (_scrollAnimation is null)
        {
            CompositionTarget.Rendering -= OnRendering;
            _ticking = false;
        }
    }

    /// <summary>回到最左边（呼出、搜索、换标签，在 SetItems 之后调）。</summary>
    public void ScrollToStart()
    {
        _scrollAnimation = null;
        Ui.ScrollHome.Reset(_scroll);
        Realize(offset: 0);
    }

    /// <summary>选中的那张卡露出来的那一块，在这个视图的坐标里（同 ClipListView.SelectedRect）；滚出可见区了是 null。</summary>
    public Rect? SelectedRect()
    {
        if (_selected < 0 || _selected >= _items.Count)
        {
            return null;
        }

        var left = ClipShelfLayout.X(_selected, _topped) - _scroll.HorizontalOffset;
        var (from, to) = (Math.Max(0, left), Math.Min(ViewportWidth, left + ClipShelfLayout.CardWidth));
        return to - from < 1 ? null : new Rect(from, ClipShelfLayout.StripPadding, to - from, ClipShelfLayout.CardHeight);
    }

    /// <summary>自检（ListTopProbe）：滚动区自己报的位置、画出来的位置（内容相对滚动区往左走了多少）、视口宽、内容宽。</summary>
    internal (double Offset, double Drawn, double Viewport, double Extent) ScrollState
        => (_scroll.HorizontalOffset, -_canvas.TransformToVisual(_scroll).TransformPoint(new Point(0, 0)).X, _scroll.ViewportWidth, _scroll.ExtentWidth);

    /// <summary>自检：像滚轮那样带惯性滚到 offset。</summary>
    internal void WheelForProbe(double offset) => _scroll.ChangeView(offset, null, null, disableAnimation: false);

    /// <summary>某一张现在建好的卡（Ctrl+K 锚点）；不在可见区附近时 null。</summary>
    public FrameworkElement? CardElement(int index) => _realized.TryGetValue(index, out var card) ? card : null;

    private double ViewportWidth => _scroll.ViewportWidth > 0 ? _scroll.ViewportWidth : ActualWidth > 0 ? ActualWidth : 1454;

    private void Realize(bool force = false, double? offset = null)
    {
        var left = offset ?? _scroll.HorizontalOffset;
        _canvas.Width = Math.Max(ClipShelfLayout.ContentWidth(_items.Count, _topped), ViewportWidth);
        var (start, end) = ClipShelfLayout.Range(ClipShelfLayout.BandOf(left), ViewportWidth, _items.Count);
        foreach (var index in _realized.Keys.Where(index => index < start || index >= end).ToList())
        {
            _canvas.Children.Remove(_realized[index]);
            _realized.Remove(index);
        }

        for (var index = start; index < end; index++)
        {
            if (_realized.ContainsKey(index))
            {
                if (force)
                {
                    _realized[index].SetSelected(index == _selected);
                }

                continue;
            }

            var card = Build(index);
            _realized[index] = card;
            _canvas.Children.Add(card);
            Canvas.SetLeft(card, ClipShelfLayout.X(index, _topped));
            Canvas.SetTop(card, ClipShelfLayout.StripPadding);
        }
    }

    private ClipCardView Build(int index)
    {
        var entry = _items[index];
        var card = new ClipCardView(entry, index, _context) { CanDrag = true };
        card.SetChecked(_checked is null ? null : _checked.Contains(entry.Id));
        card.SetSelected(index == _selected);
        card.PointerEntered += (_, _) => card.SetHovered(true);
        card.PointerExited += (_, _) => card.SetHovered(false);
        card.PointerCanceled += (_, _) => card.SetHovered(false);
        card.Tapped += (_, args) =>
        {
            args.Handled = true;
            _lastTapped = index;
            ItemTapped?.Invoke(index, Modifiers());
        };
        card.DoubleTapped += (_, args) =>
        {
            args.Handled = true;
            ItemDoubleTapped?.Invoke(_lastTapped >= 0 ? _lastTapped : index);
        };
        card.RightTapped += (_, args) =>
        {
            args.Handled = true;
            ItemRightTapped?.Invoke(index, card, args.GetPosition(card));
        };
        ClipListView.DimWhilePressed(card);
        card.DragStarting += (_, args) =>
        {
            card.Opacity = 1;
            ItemDragStarting?.Invoke(index, args);
        };
        card.DropCompleted += (_, args) => ItemDropCompleted?.Invoke(args.DropResult);
        return card;
    }

    private void OnWheel(object sender, PointerRoutedEventArgs e)
    {
        // 用户自己拨了：不再追选中的那张
        _scrollAnimation = null;
        // ScrollViewer 自己已经横着滚了（它在竖向关着时会不会转，没上机看过）就不再滚一遍
        var point = e.GetCurrentPoint(this);
        if (e.Handled || point.Properties.IsHorizontalMouseWheel)
        {
            return;
        }

        // 一格 120：横着走 120 × 0.8（和系统一格滚三行差不多远）；往下拨往右
        var target = Math.Clamp(_scroll.HorizontalOffset - point.Properties.MouseWheelDelta * 0.8, 0, _scroll.ScrollableWidth);
        _scroll.ChangeView(target, null, null, disableAnimation: true);
        e.Handled = true;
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
