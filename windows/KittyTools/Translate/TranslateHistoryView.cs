// 翻译历史（照 mac HistoryView / HistoryList，PLAN-v9-translate 8d）：整块替换浮窗的结果区（原文区不动），高 420。
// 顶上搜索框（28 高）+「全部」「收藏」两枚范围胶囊；按 今天 / 昨天 / 日期 分组（标题 24、11 semibold tertiary），行 44（原文 13、译文 12
// 各一行，右边时间 11 和黄色星标，复制后时间换成「✓ 已复制」）；一块中性高亮按前缀和定位、在行间滑动，悬停有底色；没有底栏。
// 列表只建可见区附近的行（Core 的 HistoryListLayout 算位置），一页 500 条、滚到底取下一页。
// 按键：↑↓ 选（首尾循环）、Enter / 双击重新翻译、Shift+Tab 换范围、光标在搜索词末尾时 → 和 Ctrl+K 开动作菜单（ClipPalette，同启动器）、
// Ctrl+C 复制译文（搜索框有选中的字时交还）、Ctrl+Shift+C 复制原文、Ctrl+D 收藏、Ctrl+Delete 删（不确认，Ctrl+Z 撤销）、
// Esc 先关菜单 → 清空搜索 → 关历史。右键是系统菜单，条目和 Ctrl+K 同一份。
// 动效照 mac HistoryView（PLAN-v41 复查 T23）：换「全部 / 收藏」整张列表交叉淡变（settle）；删一行、「收藏」里取消收藏那一行淡出并以左边
// 为心缩到 0.96，下面的行和分组标题滑上来，撤销删除插回的那行从上面滑下来淡入（settle）；收藏 / 取消收藏时星标从 0 长出来 / 缩没
// （settle）；复制后时间和「✓ 已复制」交叉淡变 0.12 s；悬停底 0.10 s 淡入淡出；范围胶囊换底色字色 snap、按下缩到 0.97；
// 按住 ↑↓ 连发时高亮不做动画。关了动画效果时位移、缩放都不做，只留淡变。行右边的时间和原文那一行按基线对齐（mac firstTextBaseline）。
using System.Diagnostics;
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Hosting;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace KittyTools;

internal sealed partial class TranslateHistoryView : Grid
{
    /// <summary>历史开着时结果区固定这么高（mac TranslatePanelView：历史 420）。</summary>
    public const double PanelHeight = 420;

    private const int PageSize = 500;
    private const double SideInset = 12;
    private const double Overscan = 300;

    private readonly Action<TranslationEntry> _retranslate;
    private readonly Action _close;
    private readonly Func<Microsoft.UI.WindowId> _owner;
    private readonly Action<bool> _holdOpen;
    private readonly TextBox _search;
    private readonly Button _all;
    private readonly Button _favorites;
    private readonly Grid _listHost;
    private readonly ScrollViewer _scroll;
    private readonly Canvas _canvas;
    private readonly Border _highlight;
    private readonly ClipPalette _palette = new();
    private readonly Dictionary<int, Grid> _rows = new();
    private readonly List<FrameworkElement> _headers = new();
    private FrameworkElement? _empty;

    private List<TranslationEntry> _entries = new();
    private HistoryListLayout _layout = new(Array.Empty<DateTime>(), DateTime.Now);
    private bool _favoritesOnly;
    private int _pages = 1;
    private string? _selectedId;
    private string? _copiedId;
    private int _copyTick;
    private int _hovered = -1;
    private string _savedQuery = string.Empty;

    /// <summary>列表现在照着排的搜索词。</summary>
    private string _searched = string.Empty;

    /// <summary>正在走的选中跟随滚动（逐帧采样）：曲线、起点、终点、开始的时刻。</summary>
    private (SpringSpec Spring, double From, double To, long Start)? _scrollAnimation;
    private bool _ticking;

    /// <summary>刚收藏 / 取消收藏的那一条：重建出来的行里星标长出来 / 缩没。</summary>
    private string? _starFlip;

    /// <summary>刚换成 / 换回「已复制」的那一条：重建出来的行里时间和「已复制」交叉淡变。</summary>
    private string? _copyFlip;

    public TranslateHistoryView(
        Action<TranslationEntry> retranslate, Action close, Func<Microsoft.UI.WindowId> owner, Action<bool> holdOpen)
    {
        _retranslate = retranslate;
        _close = close;
        _owner = owner;
        _holdOpen = holdOpen;
        Height = PanelHeight;
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        RowSpacing = 4;

        // ---- 搜索框 + 范围胶囊
        _search = new TextBox
        {
            PlaceholderText = T("搜索原文或译文"),
            FontSize = 13,
            Background = new SolidColorBrush(Colors.Transparent),
            BorderThickness = new Thickness(0),
            Padding = new Thickness(0),
            MinHeight = 0,
            VerticalAlignment = VerticalAlignment.Center,
        };
        SearchLine.MakePlain(_search);
        AutomationProperties.SetName(_search, T("搜索翻译历史"));
        _search.TextChanged += (_, _) => OnSearchChanged();
        var field = new Grid
        {
            Height = 28,
            Padding = new Thickness(8, 0, 8, 0),
            ColumnSpacing = 6,
            // 同原文框那种输入框（PLAN-v41 样式对齐，mac InputBox）：卡片圆角，线和焦点环由 InputRing 画
            CornerRadius = Theme.Corner("Kitty.Corner.Card"),
            Background = Theme.Brush("Kitty.Input", Theme.Argb(11, 0, 0, 0)),
            BorderBrush = new SolidColorBrush(Colors.Transparent),
            BorderThickness = new Thickness(1),
        };
        var (fieldFrame, ring) = InputRing.Wrap(field, Theme.Corner("Kitty.Corner.Card").TopLeft);
        // 焦点在框里就亮（mac isFocused: searchFocused；原文框要点过、打过字才亮，这里打开历史就是来搜的）
        _search.GotFocus += (_, _) => ring(true);
        _search.LostFocus += (_, _) => ring(false);
        field.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        field.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var magnifier = new FontIcon
        {
            Glyph = Glyphs.Search,
            FontSize = 12,
            Foreground = Theme.TertiaryText(),
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(_search, 1);
        field.Children.Add(magnifier);
        field.Children.Add(_search);
        _all = ScopeCapsule(T("全部"), () => SetScope(false));
        _favorites = ScopeCapsule(L10n.Id("translate.scope.favorites", "收藏"), () => SetScope(true));
        var top = new Grid { ColumnSpacing = 6, Margin = new Thickness(SideInset, 0, SideInset, 0) };
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        Grid.SetColumn(_all, 1);
        Grid.SetColumn(_favorites, 2);
        top.Children.Add(fieldFrame);
        top.Children.Add(_all);
        top.Children.Add(_favorites);
        Children.Add(top);

        // ---- 列表
        _canvas = new Canvas { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        _highlight = new Border
        {
            Height = HistoryListLayout.RowHeight,
            CornerRadius = Theme.Corner("Kitty.Corner.Card"),
            Background = Theme.Brush("Kitty.Fill.Selected", Theme.Argb(0x12, 0, 0, 0)),
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed,
        };
        _canvas.Children.Add(_highlight);
        _scroll = new ScrollViewer
        {
            Content = _canvas,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            HorizontalScrollMode = ScrollMode.Disabled,
            IsTabStop = false,
        };
        _scroll.ViewChanged += (_, _) =>
        {
            Realize();
            // 滚到最后一行附近时取下一页。
            if (_scroll.VerticalOffset + _scroll.ViewportHeight > _layout.TotalHeight - 200 && HasMore)
            {
                LoadMore();
            }
        };
        // 用户自己滚了：不再追选中（mac RevealsSelection：拖、滚时放弃待滚的目标）
        _scroll.AddHandler(PointerWheelChangedEvent, new PointerEventHandler((_, _) => _scrollAnimation = null), true);
        _listHost = new Grid();
        _listHost.Children.Add(_scroll);
        _listHost.Children.Add(_palette.Scrim);
        _listHost.Children.Add(_palette);
        _listHost.SizeChanged += (_, _) => Realize(force: true);
        _palette.HorizontalAlignment = HorizontalAlignment.Right;
        _palette.VerticalAlignment = VerticalAlignment.Bottom;
        _palette.Margin = new Thickness(0, 0, SideInset, SideInset);
        _palette.Closed += OnPaletteClosed;
        _palette.FilterReset += () => SetSearchQuietly(string.Empty);
        Grid.SetRow(_listHost, 1);
        Children.Add(_listHost);

        if (TranslationHistory.Instance is { } history)
        {
            // 同步落地这类可能不在 UI 线程上来：排回 UI 线程再刷。
            // 自己删、收藏、撤销时已经带着动画刷过一遍：内容一样就不再重建，免得把正在走的动画打断。
            history.Changed += () => DispatcherQueue.TryEnqueue(() =>
            {
                if (Visibility == Visibility.Visible)
                {
                    Refresh(keepSelection: true, onlyIfChanged: true);
                }
            });
        }
    }

    public TextBox SearchBox => _search;

    private bool HasMore => _entries.Count >= _pages * PageSize;

    private TranslationEntry? Selected
        => _entries.FirstOrDefault(entry => entry.Id == _selectedId) ?? _entries.FirstOrDefault();

    /// <summary>开 / 关历史时复位（搜索词、范围、菜单、页数、撤销栈）。</summary>
    public void Reset()
    {
        _palette.Close();
        SetSearchQuietly(string.Empty);
        _searched = string.Empty;
        _favoritesOnly = false;
        _pages = 1;
        _selectedId = null;
        _copiedId = null;
        TranslationHistory.Instance?.ClearUndo();
        UpdateScope();
        Refresh(keepSelection: false);
        ScrollToTop();
    }

    /// <summary>换了一整批（打开、搜索、换范围）：从头看。</summary>
    private void ScrollToTop()
    {
        _scrollAnimation = null;
        ScrollHome.Reset(_scroll);
        Realize();
    }

    public void FocusSearch() => _search.Focus(FocusState.Programmatic);

    /// <summary>UI 截图自检：选中第二条；menu 时再打开 Ctrl+K 菜单。</summary>
    internal void ApplyProbeState(bool menu)
    {
        Move(1);
        if (menu)
        {
            OpenPalette();
        }
    }

    /// <summary>历史开着时的按键（窗口的 PreviewKeyDown 先给这里）。返回 true = 已经处理。</summary>
    public bool HandleKey(KeyRoutedEventArgs e, bool control, bool shift)
    {
        if (_palette.IsOpen)
        {
            return HandlePaletteKey(e, control, shift);
        }

        switch (e.Key)
        {
            case VirtualKey.Up when !control:
                Move(-1, e.KeyStatus.WasKeyDown);
                return true;
            case VirtualKey.Down when !control:
                Move(1, e.KeyStatus.WasKeyDown);
                return true;
            case VirtualKey.Enter when !control && !shift:
                if (Selected is { } entry)
                {
                    _retranslate(entry);
                }
                else
                {
                    SystemSound.Beep(e);
                }

                return true;
            case VirtualKey.Tab when shift && !control:
                SetScope(!_favoritesOnly);
                return true;
            case VirtualKey.Right when !control && Selected is not null && CaretAtEnd:
                OpenPalette();
                return true;
            case VirtualKey.Escape:
                if (_search.Text.Length > 0)
                {
                    _search.Text = string.Empty;
                }
                else
                {
                    _close();
                }

                return true;
            case VirtualKey.K when control:
                // 没有选中的记录时不打开，响一声（mac toggleActions）
                if (Selected is null)
                {
                    SystemSound.Beep(e);
                }
                else
                {
                    OpenPalette();
                }

                return true;
            case VirtualKey.C when control && shift:
                Do(e, entry => Copy(entry, source: true));
                return true;
            case VirtualKey.C when control && _search.SelectionLength == 0:
                Do(e, entry => Copy(entry, source: false));
                return true;
            case VirtualKey.D when control:
                Do(e, ToggleFavorite);
                return true;
            case VirtualKey.Delete when control:
                Do(e, Delete);
                return true;
            case VirtualKey.Z when control && TranslationHistory.Instance?.CanUndo == true:
                UndoDelete();
                return true;
        }

        return false;
    }

    private bool CaretAtEnd => _search.SelectionLength == 0 && _search.SelectionStart == _search.Text.Length;

    private void Do(KeyRoutedEventArgs e, Action<TranslationEntry> action)
    {
        if (Selected is { } entry)
        {
            action(entry);
        }
        else
        {
            SystemSound.Beep(e);
        }
    }

    private void OnSearchChanged()
    {
        if (_palette.IsOpen)
        {
            _palette.SetFilter(_search.Text);
            return;
        }

        // 字和列表现在照着排的一样就不重搜（启动器、剪贴板同款）：WinUI 的 TextChanged 是之后才发的，关掉菜单把搜索词放回去那一下
        // 到这里时菜单早关了——当成用户改了字的话，选中跳回第一条
        if (_search.Text == _searched)
        {
            return;
        }

        _searched = _search.Text;
        _pages = 1;
        _selectedId = null;
        Refresh(keepSelection: false);
        ScrollToTop();
    }

    /// <summary>程序自己改搜索框里的字（菜单开关时换过滤词）：TextChanged 之后照样来，OnSearchChanged 认「字其实没变」。</summary>
    private void SetSearchQuietly(string text)
    {
        _search.Text = text;
        _search.SelectionStart = text.Length;
    }

    private void SetScope(bool favoritesOnly)
    {
        if (favoritesOnly == _favoritesOnly)
        {
            return;
        }

        _favoritesOnly = favoritesOnly;
        _pages = 1;
        _selectedId = null;
        UpdateScope();
        // 换整张列表：交叉淡变（mac 2026-12-09 设置焕新 5b A5，settle），整块换，不让一行行各自挪。
        Crossfade(() =>
        {
            Refresh(keepSelection: false);
            ScrollToTop();
        });
    }

    private void UpdateScope()
    {
        StyleCapsule(_all, !_favoritesOnly);
        StyleCapsule(_favorites, _favoritesOnly);
    }

    // ---- 列表

    /// <summary>
    /// 重查、重建列表。onlyIfChanged：内容（编号、收藏、原文、译文、时间）和眼下一样就什么都不做。
    /// animate（删、撤销删除、收藏 / 取消收藏：mac 这几处包在 withAnimation(settle) 里）：不在了的行淡出缩到 0.96、不在了的分组标题
    /// 淡出，还在的行和标题从原来的位置滑到新位置，新出现的行从上面滑下来淡入，高亮 snap；列表空了 / 从空变有时整块交叉淡变。
    /// </summary>
    private void Refresh(bool keepSelection, bool onlyIfChanged = false, bool animate = false)
    {
        if (TranslationHistory.Instance is not { } history)
        {
            return;
        }

        var query = _palette.IsOpen ? _savedQuery : _search.Text;
        var entries = history.Search(query, _favoritesOnly, limit: _pages * PageSize);
        if (onlyIfChanged && SameRows(entries, _entries))
        {
            return;
        }

        if (!keepSelection)
        {
            // 换了一批（搜索、换范围、重新打开）：还没走完的跟随滚动作废，调用方自己摆滚动位置
            _scrollAnimation = null;
        }

        animate = animate && IsLoaded && Visibility == Visibility.Visible;
        if (animate && (entries.Count == 0) != (_entries.Count == 0))
        {
            Crossfade(() => Refresh(keepSelection));
            return;
        }

        Dictionary<string, double>? oldTops = null;
        Dictionary<string, double>? oldHeaders = null;
        if (animate)
        {
            oldTops = new Dictionary<string, double>(StringComparer.Ordinal);
            for (var index = 0; index < _entries.Count; index++)
            {
                oldTops.TryAdd(_entries[index].Id, _layout.Top(index));
            }

            oldHeaders = new Dictionary<string, double>(StringComparer.Ordinal);
            foreach (var (title, top) in _layout.Headers)
            {
                oldHeaders.TryAdd(title, top);
            }
        }

        // 上一次删 / 撤销还没滑完的（连着按删除）：新的一行接着旧的那一行眼下的位置走
        var sliding = new Dictionary<string, double>(StringComparer.Ordinal);
        foreach (var piece in _rows.Values.Concat(_headers))
        {
            if (piece.Tag is string key && Motion.ShiftOf(piece).Y is var rest && Math.Abs(rest) > 0.5)
            {
                sliding[key] = rest;
            }
        }

        _entries = entries;
        if (!keepSelection || _entries.All(entry => entry.Id != _selectedId))
        {
            _selectedId = _entries.FirstOrDefault()?.Id;
        }

        var times = _entries.Select(entry => DateTimeOffset.FromUnixTimeMilliseconds(entry.CreatedAt).LocalDateTime).ToList();
        _layout = new HistoryListLayout(times, DateTime.Now);
        var ids = animate ? _entries.Select(entry => entry.Id).ToHashSet(StringComparer.Ordinal) : null;
        foreach (var row in _rows.Values)
        {
            if (ids is not null && row.Tag is string id && !ids.Contains(id))
            {
                // 不在了的这一行留在原处淡出、缩到 0.96（mac rowTransition 的 removal），走完再拿掉
                row.IsHitTestVisible = false;
                Motion.ShrinkOut(row, 0.96f, () => _canvas.Children.Remove(row));
            }
            else
            {
                _canvas.Children.Remove(row);
            }
        }

        _rows.Clear();
        var titles = animate ? _layout.Headers.Select(header => header.Title).ToHashSet(StringComparer.Ordinal) : null;
        foreach (var header in _headers)
        {
            if (titles is not null && header.Tag is string title && !titles.Contains(title))
            {
                Motion.Crossfade(header, show: false, fromZero: false, animate: true, done: () => _canvas.Children.Remove(header));
            }
            else
            {
                _canvas.Children.Remove(header);
            }
        }

        _headers.Clear();
        _hovered = -1;
        foreach (var (title, top) in _layout.Headers)
        {
            var header = Header(title);
            Canvas.SetTop(header, top);
            Canvas.SetLeft(header, SideInset);
            _headers.Add(header);
            _canvas.Children.Add(header);
            if (oldHeaders is null)
            {
                continue;
            }

            if (!oldHeaders.TryGetValue(title, out var was))
            {
                Motion.SettleIn(header);
            }
            else if (was - top + sliding.GetValueOrDefault(title) is var moved && Math.Abs(moved) > 0.5)
            {
                Motion.SlideOn(header, 0, moved, MotionCurve.Settle);
            }
        }

        ShowEmpty();
        Realize(force: true);
        if (oldTops is not null)
        {
            foreach (var (index, row) in _rows)
            {
                var top = _layout.Top(index);
                if (!oldTops.TryGetValue(_entries[index].Id, out var was))
                {
                    // 新出现的（撤销删除插回的）：从上面一行高的地方滑下来、淡入（mac .move(edge: .top) + .opacity）
                    Motion.SlideOn(row, 0, -HistoryListLayout.RowHeight, MotionCurve.Settle);
                    Motion.SettleIn(row);
                }
                else if (was - top + sliding.GetValueOrDefault(_entries[index].Id) is var moved && Math.Abs(moved) > 0.5)
                {
                    Motion.SlideOn(row, 0, moved, MotionCurve.Settle);
                }
            }
        }

        _starFlip = null;
        MoveHighlight(animate ? MotionCurve.Snap : MotionCurve.Instant);
    }

    /// <summary>两份列表画出来一样（编号、收藏、原文、译文、时间都一样）。</summary>
    private static bool SameRows(List<TranslationEntry> a, List<TranslationEntry> b)
    {
        if (a.Count != b.Count)
        {
            return false;
        }

        for (var index = 0; index < a.Count; index++)
        {
            var (x, y) = (a[index], b[index]);
            if (x.Id != y.Id || x.Favorite != y.Favorite || x.CreatedAt != y.CreatedAt || x.Source != y.Source || x.Result != y.Result)
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>
    /// 整块换内容时的交叉淡变（mac 换范围的 .id + .transition(.opacity)，settle；关了动画效果 0.2 s）：眼下的行、分组标题、高亮（复制一块）
    /// 或空状态挪进一层替身，按眼下的滚动位置摆好、裁在列表区里，淡出后拿掉；change 同步换好新内容，新内容淡入。没上屏时直接换。
    /// </summary>
    private void Crossfade(Action change)
    {
        var detached = DetachContent();
        if (detached is null)
        {
            change();
            return;
        }

        Grid ghost = detached;
        _listHost.Children.Insert(_listHost.Children.IndexOf(_scroll) + 1, ghost);
        change();

        // 替身刚挂上去：等它进了可视树再淡出（Crossfade 对还没进树的直接到位）
        void FadeGhost() => Motion.Crossfade(ghost, show: false, fromZero: false, animate: true, done: () => _listHost.Children.Remove(ghost));
        if (ghost.XamlRoot is not null)
        {
            FadeGhost();
        }
        else
        {
            void OnLoaded(object sender, RoutedEventArgs args)
            {
                ghost.Loaded -= OnLoaded;
                FadeGhost();
            }

            ghost.Loaded += OnLoaded;
        }

        if (_entries.Count > 0)
        {
            Motion.SettleIn(_scroll);
        }
        else if (_empty is not null)
        {
            Motion.SettleIn(_empty);
        }
    }

    /// <summary>把眼下画着的内容挪进一层替身（不接鼠标）；没上屏、什么都没画时给 null。</summary>
    private Grid? DetachContent()
    {
        if (!IsLoaded || _listHost.ActualWidth <= 0 || _listHost.ActualHeight <= 0)
        {
            return null;
        }

        var ghost = new Grid
        {
            IsHitTestVisible = false,
            Clip = new RectangleGeometry { Rect = new Windows.Foundation.Rect(0, 0, _listHost.ActualWidth, _listHost.ActualHeight) },
        };
        if (_empty is not null)
        {
            _listHost.Children.Remove(_empty);
            ghost.Children.Add(_empty);
            _empty = null;
            return ghost;
        }

        if (_scroll.Visibility != Visibility.Visible)
        {
            return null;
        }

        var canvas = new Canvas
        {
            Width = _canvas.Width,
            Height = _canvas.Height,
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top,
            RenderTransform = new TranslateTransform { Y = -_scroll.VerticalOffset },
        };
        var selected = _entries.FindIndex(entry => entry.Id == Selected?.Id);
        if (_highlight.Visibility == Visibility.Visible && selected >= 0)
        {
            var copy = new Border
            {
                Width = _highlight.Width,
                Height = _highlight.Height,
                CornerRadius = _highlight.CornerRadius,
                Background = _highlight.Background,
            };
            Canvas.SetLeft(copy, SideInset);
            Canvas.SetTop(copy, _layout.Top(selected));
            canvas.Children.Add(copy);
        }

        foreach (var element in _headers.Concat<FrameworkElement>(_rows.Values).ToList())
        {
            _canvas.Children.Remove(element);
            canvas.Children.Add(element);
        }

        _headers.Clear();
        _rows.Clear();
        _hovered = -1;
        ghost.Children.Add(canvas);
        return ghost;
    }

    private void LoadMore()
    {
        if (!HasMore)
        {
            return;
        }

        _pages++;
        Refresh(keepSelection: true);
    }

    private double RowWidth => Math.Max(0, (_listHost.ActualWidth > 0 ? _listHost.ActualWidth : 396) - 2 * SideInset);

    /// <summary>建出可见区附近的行、拿掉远的，按前缀和摆好。</summary>
    private void Realize(bool force = false)
    {
        var width = RowWidth;
        _canvas.Width = width + 2 * SideInset;
        _canvas.Height = _layout.TotalHeight + HistoryListLayout.ScrollMargin;
        var from = _scroll.VerticalOffset - Overscan;
        var to = _scroll.VerticalOffset + Math.Max(_scroll.ViewportHeight, 1) + Overscan;
        foreach (var index in _rows.Keys.Where(index => _layout.Top(index) + HistoryListLayout.RowHeight < from || _layout.Top(index) > to).ToList())
        {
            _canvas.Children.Remove(_rows[index]);
            _rows.Remove(index);
        }

        for (var index = 0; index < _entries.Count; index++)
        {
            var top = _layout.Top(index);
            if (top + HistoryListLayout.RowHeight < from || top > to)
            {
                continue;
            }

            if (!_rows.TryGetValue(index, out var row))
            {
                row = Row(index);
                _rows[index] = row;
                _canvas.Children.Add(row);
            }
            else if (!force)
            {
                continue;
            }

            row.Width = width;
            Canvas.SetLeft(row, SideInset);
            Canvas.SetTop(row, top);
        }

        foreach (var header in _headers)
        {
            header.Width = width;
        }

        _highlight.Width = width;
    }

    private Grid Row(int index)
    {
        var entry = _entries[index];
        var row = new Grid
        {
            Height = HistoryListLayout.RowHeight,
            Background = new SolidColorBrush(Colors.Transparent),
            Tag = entry.Id,
        };
        // 悬停底单独一层，透明度放在合成层上 0.10 s 淡入淡出（mac Style.Curve.hover）；选中的行不画（高亮已经在它下面）
        var hover = new Border
        {
            CornerRadius = Theme.Corner("Kitty.Corner.Card"),
            Background = Theme.Brush("Kitty.Fill.Hover", Theme.Argb(0x0A, 0, 0, 0)),
            IsHitTestVisible = false,
        };
        ElementCompositionPreview.GetElementVisual(hover).Opacity = index == _hovered && entry.Id != Selected?.Id ? 1f : 0f;
        row.Children.Add(hover);

        // 原文、译文两行间距 2；右边时间在上、星标在下（间距 4）。时间和原文同一排、都贴着这一排的底边：两行的基线对齐
        // （mac HStack(alignment: .firstTextBaseline)）；13 和 11 号字的降部差约 0.5，时间往上让 0.5。
        // 左右两块之间至少 24（mac HStack spacing 8 + Spacer(minLength: 8) + 8）：原文长时离时间这么远就截。
        var body = new Grid { Margin = new Thickness(10, 0, 10, 0), ColumnSpacing = 24, VerticalAlignment = VerticalAlignment.Center };
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        body.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        var source = new TextBlock
        {
            Text = OneLine(entry.Source),
            FontSize = 13,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Bottom,
        };
        var result = new TextBlock
        {
            Text = OneLine(entry.Result),
            FontSize = 12,
            Foreground = Theme.SecondaryText(),
            TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 2, 0, 0),
        };
        Grid.SetRow(result, 1);
        var copied = entry.Id == _copiedId;
        var time = new Grid
        {
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(0, 0, 0, 0.5),
        };
        var label = TimeLabel(entry, copied);
        time.Children.Add(label);
        if (entry.Id == _copyFlip)
        {
            // 换成 / 换回「已复制」：两样叠在一起交叉淡变（mac contentTransition(.opacity)，easeOut 0.12 s）
            var before = TimeLabel(entry, !copied);
            time.Children.Add(before);
            Motion.FadeIn(label, MotionCurves.FadeInSeconds);
            Motion.EaseOut(before, 0f, MotionCurves.FadeInSeconds);
        }

        Grid.SetColumn(time, 1);
        body.Children.Add(source);
        body.Children.Add(result);
        body.Children.Add(time);
        if (entry.Favorite || entry.Id == _starFlip)
        {
            var star = new FontIcon
            {
                Glyph = Glyphs.StarFilled,
                FontSize = 10,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 4, 0, 0),
                Foreground = Theme.Brush("Kitty.Favorite", Theme.Argb(255, 0xFF, 0xCC, 0x00)),
            };
            Grid.SetRow(star, 1);
            Grid.SetColumn(star, 1);
            body.Children.Add(star);
            if (entry.Id == _starFlip)
            {
                // 收藏时从 0 长出来、取消收藏时缩没（mac .scale + .opacity，settle）
                if (entry.Favorite)
                {
                    Motion.Grow(star, 0f, MotionCurve.Settle);
                }
                else
                {
                    star.Loaded += (_, _) => Motion.ShrinkOut(star, 0f, () => star.Visibility = Visibility.Collapsed, anchorX: 0.5);
                }
            }
        }

        row.Children.Add(body);
        AutomationProperties.SetName(row, entry.Favorite
            ? T("{0}，译文：{1}，已收藏", entry.Source, entry.Result)
            : T("{0}，译文：{1}", entry.Source, entry.Result));
        SpeakSelected(row, entry.Id == Selected?.Id);

        row.PointerEntered += (_, _) => SetHover(index, true);
        row.PointerExited += (_, _) => SetHover(index, false);
        row.Tapped += (_, args) =>
        {
            args.Handled = true;
            _palette.Close();
            Select(entry.Id, MotionCurve.Glide);
        };
        row.DoubleTapped += (_, args) =>
        {
            args.Handled = true;
            _retranslate(entry);
        };
        row.RightTapped += (_, args) =>
        {
            args.Handled = true;
            Select(entry.Id, MotionCurve.Glide);
            ContextMenu(entry).ShowAt(row, args.GetPosition(row));
        };
        return row;
    }

    /// <summary>行右边那一格：时间（11 tertiary，分组已写日期，只写时:分）或「✓ 已复制」（对勾图标 + tertiary 字）。</summary>
    private static StackPanel TimeLabel(TranslationEntry entry, bool copied)
    {
        var label = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 3,
            HorizontalAlignment = HorizontalAlignment.Right,
            VerticalAlignment = VerticalAlignment.Bottom,
        };
        if (copied)
        {
            label.Children.Add(new FontIcon
            {
                Glyph = Glyphs.Check,
                FontSize = 10,
                Foreground = Theme.TertiaryText(),
                VerticalAlignment = VerticalAlignment.Center,
            });
        }

        label.Children.Add(new TextBlock
        {
            Text = copied ? T("已复制") : HistoryListLayout.RowTime(DateTimeOffset.FromUnixTimeMilliseconds(entry.CreatedAt).LocalDateTime),
            FontSize = 11,
            Foreground = Theme.TertiaryText(),
            VerticalAlignment = VerticalAlignment.Bottom,
        });
        return label;
    }

    private static void ShowHover(Grid row, bool shown, bool fade)
    {
        if (row.Children.Count == 0 || row.Children[0] is not Border hover)
        {
            return;
        }

        if (fade)
        {
            Motion.Hover(hover, shown);
        }
        else
        {
            var visual = ElementCompositionPreview.GetElementVisual(hover);
            visual.StopAnimation("Opacity");
            visual.Opacity = shown ? 1f : 0f;
        }
    }

    /// <summary>悬停底 0.10 s 淡入淡出（mac hover），选中的那行不画；移出时只清自己（快速划过时下一行的「移入」可能先到）。</summary>
    private void SetHover(int index, bool inside)
    {
        if (!inside && _hovered != index)
        {
            return;
        }

        if (_hovered >= 0 && _hovered != index && _rows.TryGetValue(_hovered, out var old))
        {
            ShowHover(old, false, fade: true);
        }

        _hovered = inside ? index : -1;
        if (_rows.TryGetValue(index, out var row))
        {
            ShowHover(row, inside && _entries[index].Id != Selected?.Id, fade: true);
        }
    }

    private void Select(string id, MotionCurve curve)
    {
        _selectedId = id;
        // 选中换到悬停着的那行：它的悬停底直接收掉（高亮滑过去，不和它叠着淡）
        if (_hovered >= 0 && _rows.TryGetValue(_hovered, out var hovered))
        {
            ShowHover(hovered, _entries[_hovered].Id != id, fade: false);
        }

        MoveHighlight(curve);
        Reveal(curve);
    }

    /// <summary>↑↓：单按首尾循环、按住连发到头就停（ListStep）；还有下一页时 ↓ 走过最后一条先取下一页再往下走；连发时高亮不做动画（mac isKeyRepeat → instant）。</summary>
    private void Move(int offset, bool repeat = false)
    {
        if (_entries.Count == 0)
        {
            return;
        }

        var current = Math.Max(0, _entries.FindIndex(entry => entry.Id == _selectedId));
        if (offset > 0 && current + offset >= _entries.Count && HasMore)
        {
            LoadMore();
        }

        var next = ListStep.Next(current, offset, _entries.Count, repeat);
        if (repeat && next == current)
        {
            return;
        }

        Select(_entries[next].Id, repeat ? MotionCurve.Instant : MotionCurve.Snap);
        // 焦点一直在搜索框：说出选中的原文和译文开头（PLAN-v30 §3，mac A1）
        var entry = _entries[next];
        ScreenReader.AnnounceSettled(this, () => entry.Source, () => SelectionAnnouncement.Excerpt(entry.Result));
    }

    private void MoveHighlight(MotionCurve curve)
    {
        var index = _entries.FindIndex(entry => entry.Id == Selected?.Id);
        foreach (var (at, row) in _rows)
        {
            SpeakSelected(row, at == index);
        }

        if (index < 0)
        {
            _highlight.Visibility = Visibility.Collapsed;
            return;
        }

        _highlight.Visibility = Visibility.Visible;
        _highlight.Width = RowWidth;
        Canvas.SetLeft(_highlight, SideInset);
        Motion.SlideTo(_highlight, 0, _layout.Top(index), Motion.Reduced ? MotionCurve.Instant : curve);
    }

    /// <summary>
    /// 选中跟随滚动（mac RevealsSelection，跟高亮同一条曲线：键盘 snap、点选 glide、连发 instant）：逐帧按 Core 的 SpringEase 采样
    /// （ScrollViewer 自己的滚动动画不是这条曲线）；看不看得见按还在走的那段滚动的终点判断；用户自己滚了就不再追。
    /// </summary>
    private void Reveal(MotionCurve curve = MotionCurve.Instant)
    {
        var index = _entries.FindIndex(entry => entry.Id == Selected?.Id);
        var destination = _scrollAnimation?.To ?? _scroll.VerticalOffset;
        if (_layout.Reveal(index, destination, _scroll.ViewportHeight) is not { } target)
        {
            return;
        }

        if (MotionCurves.Effective(curve, Motion.Reduced) is not { } spring)
        {
            _scrollAnimation = null;
            _scroll.ChangeView(null, target, null, disableAnimation: true);
            Realize();
            return;
        }

        _scrollAnimation = (spring, _scroll.VerticalOffset, target, Stopwatch.GetTimestamp());
        if (!_ticking)
        {
            _ticking = true;
            CompositionTarget.Rendering += OnRendering;
        }
    }

    private void OnRendering(object? sender, object e)
    {
        if (_scrollAnimation is { } scroll)
        {
            var seconds = Stopwatch.GetElapsedTime(scroll.Start).TotalSeconds;
            var done = seconds >= scroll.Spring.SettleSeconds;
            var value = SpringEase.Lerp(scroll.From, scroll.To, scroll.Spring, seconds);
            _scroll.ChangeView(null, value, null, disableAnimation: true);
            _scrollAnimation = done ? null : scroll;
            if (!done)
            {
                return;
            }
        }

        CompositionTarget.Rendering -= OnRendering;
        _ticking = false;
    }

    private void ShowEmpty()
    {
        if (_empty is not null)
        {
            _listHost.Children.Remove(_empty);
            _empty = null;
        }

        _scroll.Visibility = _entries.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (_entries.Count > 0)
        {
            return;
        }

        var empty = _search.Text.Length > 0 && !_palette.IsOpen
            ? EmptyState.Create(Glyphs.Search, T("没有匹配的记录"), string.Empty)
            : _favoritesOnly
                ? EmptyState.Create(Glyphs.Star, T("还没有收藏"), T("翻译完按 Ctrl+D 收藏，收藏就是生词本"))
                : EmptyState.Create(Glyphs.Clock, T("还没有翻译历史"), T("翻译过的原文和译文会记在这里"));
        if (_search.Text.Length > 0 && !_palette.IsOpen)
        {
            // 「清除搜索和筛选」（同剪贴板的空状态）：搜索词和「只看收藏」一起清；清字那一下 TextChanged 照新的范围重查
            var clear = new HyperlinkButton
            {
                Content = T("清除搜索和筛选"),
                Padding = new Thickness(0),
                FontSize = Theme.FontSize("Kitty.FontSize.Meta"),
                Foreground = new SolidColorBrush(Theme.AccentTextColor),
                HorizontalAlignment = HorizontalAlignment.Center,
                IsTabStop = false,
            };
            clear.Click += (_, _) =>
            {
                _favoritesOnly = false;
                UpdateScope();
                _search.Text = string.Empty;
                FocusSearch();
            };
            empty.Children.Add(clear);
        }

        // 四周留白同浮窗的结果区（mac emptyStateInset；EmptyState 自己留的是 24）
        empty.Padding = new Thickness(20);
        _empty = empty;
        _listHost.Children.Insert(0, empty);
    }

    // ---- 动作

    private void Copy(TranslationEntry entry, bool source)
    {
        var text = source ? entry.Source : entry.Result;
        if (!ClipboardWriter.WriteText(text))
        {
            NoticeHost.Show(T("没能复制"), T("剪贴板被别的程序占着"), NoticeTone.Error);
            return;
        }

        // 原文、译文都是本 App 给出的文字：同时记进剪贴板历史。
        ClipboardService.Instance?.MarkOwnWrite();
        ClipboardService.Instance?.Store.RecordOwnText(text);
        var flips = _copiedId != entry.Id;
        if (_copiedId is { } other && other != entry.Id)
        {
            // 上一条的「已复制」换回时间（mac 同一时刻只有一条是「已复制」；原来那一条要等滚走重建才换回来）
            _copiedId = null;
            RebuildRow(other, flips: true);
        }

        _copiedId = entry.Id;
        var tick = ++_copyTick;
        RebuildRow(entry.Id, flips);
        Announce(source ? T("已复制原文") : T("已复制译文"));
        _ = ClearCopiedAsync(tick, entry.Id);
    }

    private async Task ClearCopiedAsync(int tick, string id)
    {
        await Task.Delay(TranslateCoordinator.CopiedHold);
        if (tick == _copyTick)
        {
            _copiedId = null;
            RebuildRow(id, flips: true);
        }
    }

    /// <summary>重建一行（复制后换「已复制」、到点换回时间）；flips 时时间和「已复制」交叉淡变。</summary>
    private void RebuildRow(string id, bool flips = false)
    {
        var index = _entries.FindIndex(entry => entry.Id == id);
        if (index >= 0 && _rows.Remove(index, out var old))
        {
            _canvas.Children.Remove(old);
            _copyFlip = flips ? id : null;
            Realize(force: true);
            _copyFlip = null;
        }
    }

    private void ToggleFavorite(TranslationEntry entry)
    {
        // 「收藏」范围里取消收藏会让这行消失：选中挪到下一条。
        if (_favoritesOnly && entry.Favorite)
        {
            MoveSelectionAway(entry);
        }

        // 「全部」里这一行的星标长出来 / 缩没；「收藏」里取消收藏的那一行淡出缩没、下面的滑上来（settle）
        _starFlip = _favoritesOnly ? null : entry.Id;
        TranslationHistory.Instance?.SetFavorite(entry.Id, !entry.Favorite);
        Refresh(keepSelection: true, animate: true);
        Announce(entry.Favorite ? T("已取消收藏") : T("已收藏"));
    }

    private void Delete(TranslationEntry entry)
    {
        MoveSelectionAway(entry);
        TranslationHistory.Instance?.Delete(entry.Id);
        Refresh(keepSelection: true, animate: true);
        NoticeHost.ShowWith(T("已删除"), T("Ctrl+Z 可以撤销"), NoticeTone.Normal, Glyphs.Delete, null, new NoticeAction(T("撤销"), UndoDelete));
    }

    private void UndoDelete()
    {
        if (TranslationHistory.Instance?.Undo() is { } entry)
        {
            _selectedId = entry.Id;
            Refresh(keepSelection: true, animate: true);
            Reveal(MotionCurve.Snap);
            Announce(T("已恢复"));
        }
    }

    private void MoveSelectionAway(TranslationEntry entry)
    {
        var index = _entries.FindIndex(item => item.Id == entry.Id);
        if (Selected?.Id != entry.Id || index < 0)
        {
            return;
        }

        var rest = _entries.Where(item => item.Id != entry.Id).ToList();
        _selectedId = rest.Count == 0 ? null : rest[Math.Min(index, rest.Count - 1)].Id;
    }

    /// <summary>一条记录的动作（Ctrl+K 和右键同一份）：单条操作 ｜ 导出（4 种）、清空历史…</summary>
    private List<PaletteItem> Actions(TranslationEntry entry)
    {
        var exports = HistoryMenu.Exports
            .Select(export => new PaletteItem(export.Title, export.FavoritesOnly ? Glyphs.Star : Glyphs.Clock, 0,
                () => _ = ExportAsync(export.FavoritesOnly, export.Anki)))
            .ToList();
        var items = new List<PaletteItem>
        {
            new(T("重新翻译"), Glyphs.Refresh, 0, () => _retranslate(entry), "Enter"),
            new(T("复制译文"), Glyphs.Copy, 0, () => Copy(entry, source: false), "Ctrl+C"),
            new(T("复制原文"), Glyphs.Quote, 0, () => Copy(entry, source: true), "Ctrl+Shift+C"),
            new(entry.Favorite ? T("取消收藏") : T("收藏"), entry.Favorite ? Glyphs.StarOff : Glyphs.Star, 0,
                () => ToggleFavorite(entry), "Ctrl+D"),
            new(T("删除"), Glyphs.Delete, 0, () => Delete(entry), "Ctrl+Delete", Danger: true),
            new(T("导出"), Glyphs.Export, 1, null, Submenu: exports),
        };
        // 记成便签（PLAN-v29 N1，mac 4322f41d）：原文记成一条新便签，排在「复制原文」后面；跟着便签的开关
        if (Features.IsOn(Feature.Notes))
        {
            items.Insert(3, new PaletteItem(T("记成便签"), Glyphs.NoteFromSelection, 0, () => NotesHost.RecordAsNote(entry.Source)));
        }

        var (total, favorites) = TranslationHistory.Instance?.Counts() ?? (0, 0);
        if (total > favorites)
        {
            items.Add(new PaletteItem(T("清空历史…"), Glyphs.ClearAll, 1, () => _ = ClearAsync(), Danger: true));
        }

        return items;
    }

    private async Task ExportAsync(bool favoritesOnly, bool anki)
    {
        // 文件对话框是另一扇窗：开着时浮窗别因为失去激活收起来。
        _holdOpen(true);
        try
        {
            await HistoryMenu.ExportAsync(_owner(), favoritesOnly, anki);
        }
        finally
        {
            _holdOpen(false);
        }
    }

    private async Task ClearAsync()
    {
        if (XamlRoot is { } root)
        {
            await HistoryMenu.ConfirmClearAsync(root);
        }
    }

    /// <summary>Ctrl+K / →：没有选中的记录时不打开；开着再按是关。</summary>
    private void OpenPalette()
    {
        if (_palette.IsOpen)
        {
            _palette.Close();
            return;
        }

        if (Selected is not { } entry)
        {
            return;
        }

        _savedQuery = _search.Text;
        SetSearchQuietly(string.Empty);
        _palette.Open("actions", Actions(entry));
        _search.PlaceholderText = T("搜索操作");
        FocusSearch();
    }

    private void OnPaletteClosed()
    {
        SetSearchQuietly(_savedQuery);
        _savedQuery = string.Empty;
        _search.PlaceholderText = T("搜索原文或译文");
        FocusSearch();
    }

    /// <summary>
    /// 菜单开着时的按键（同启动器）：↑↓ 选、Enter 执行、→ 进子列表、过滤词为空时 ← / Esc 回上一级再关；菜单行右边写着的 Ctrl 组合键
    /// 先关菜单再照常做。false = 归过滤框。
    /// </summary>
    private bool HandlePaletteKey(KeyRoutedEventArgs e, bool control, bool shift)
    {
        switch (e.Key)
        {
            case VirtualKey.Escape:
            case VirtualKey.Left when _search.Text.Length == 0:
                if (!_palette.Back())
                {
                    _palette.Close();
                }

                return true;
            case VirtualKey.Up:
                _palette.Move(-1);
                return true;
            case VirtualKey.Down:
                _palette.Move(1);
                return true;
            case VirtualKey.Enter:
                // 一条都没搜到：响一声，菜单留着（mac handleMenuCommand）
                if (!_palette.Activate())
                {
                    SystemSound.Beep(e);
                }

                return true;
            case VirtualKey.Right when CaretAtEnd:
                _palette.EnterSelected();
                return true;
            case VirtualKey.K when control:
                _palette.Close();
                return true;
            // 过滤框里有字时 Ctrl+Delete、Ctrl+Z 是在改过滤词，选中了几个字时 Ctrl+C 是在拷过滤词（mac HistoryList.handleKeyEquivalent）
            case VirtualKey.C when control && (shift || _search.SelectionLength == 0):
            case VirtualKey.D when control:
            case VirtualKey.Delete when control && _search.Text.Length == 0:
            case VirtualKey.Z when control && _search.Text.Length == 0 && TranslationHistory.Instance?.CanUndo == true:
                _palette.Close();
                return HandleKey(e, control, shift);
        }

        return false;
    }

    /// <summary>右键：系统菜单，条目和 Ctrl+K 同一份（分节是分隔线、子菜单是子菜单，不写键位）。</summary>
    private MenuFlyout ContextMenu(TranslationEntry entry)
    {
        var menu = new MenuFlyout();
        var section = 0;
        foreach (var item in Actions(entry))
        {
            if (item.Section != section)
            {
                section = item.Section;
                menu.Items.Add(new MenuFlyoutSeparator());
            }

            if (item.Submenu is { } submenu)
            {
                var sub = new MenuFlyoutSubItem { Text = item.Title };
                foreach (var child in submenu)
                {
                    sub.Items.Add(MenuItem(child));
                }

                menu.Items.Add(sub);
            }
            else
            {
                menu.Items.Add(MenuItem(item));
            }
        }

        return menu;
    }

    private static MenuFlyoutItem MenuItem(PaletteItem item)
    {
        var menuItem = new MenuFlyoutItem { Text = item.Title };
        if (item.Run is { } run)
        {
            menuItem.Click += (_, _) => run();
        }

        if (item.Danger)
        {
            menuItem.Foreground = Theme.Critical();
        }

        return menuItem;
    }

    // ---- 小零件

    /// <summary>读屏的「已选中」（mac .isSelected）：选中的那一行、生效的范围。</summary>
    private static void SpeakSelected(FrameworkElement element, bool on)
        => AutomationProperties.SetItemStatus(element, on ? T("已选中") : string.Empty);

    private void Announce(string text)
    {
        var peer = Microsoft.UI.Xaml.Automation.Peers.FrameworkElementAutomationPeer.FromElement(_search)
                   ?? Microsoft.UI.Xaml.Automation.Peers.FrameworkElementAutomationPeer.CreatePeerForElement(_search);
        peer?.RaiseNotificationEvent(
            Microsoft.UI.Xaml.Automation.Peers.AutomationNotificationKind.ActionCompleted,
            Microsoft.UI.Xaml.Automation.Peers.AutomationNotificationProcessing.ImportantMostRecent,
            text,
            "translate.history");
    }

    /// <summary>
    /// 范围胶囊（22 高，mac ScopeCapsule）：选中的强调色 0.16 底 + 强调色字，没选中的无底 secondary 字；plain——系统按钮模板的
    /// 悬停 / 按下底色都不要，按下缩到 0.97（PressScale）；换选中时底色、字色 snap（关了动画效果直接换）。底单独一层，透明度走弹簧。
    /// </summary>
    private static Button ScopeCapsule(string title, Action select)
    {
        var pill = new Grid { Height = 22 };
        pill.Children.Add(new Border { CornerRadius = new CornerRadius(11) });
        pill.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 12,
            FontWeight = FontWeights.Medium,
            Margin = new Thickness(10, 0, 10, 0),
            VerticalAlignment = VerticalAlignment.Center,
            Foreground = Theme.SecondaryText(),
        });
        var button = new Button
        {
            Content = pill,
            Padding = new Thickness(0),
            MinHeight = 0,
            MinWidth = 0,
            Background = new SolidColorBrush(Colors.Transparent),
            BorderThickness = new Thickness(0),
            VerticalAlignment = VerticalAlignment.Center,
            IsTabStop = false,
        };
        var clear = new SolidColorBrush(Colors.Transparent);
        foreach (var key in new[] { "ButtonBackgroundPointerOver", "ButtonBackgroundPressed", "ButtonBorderBrushPointerOver", "ButtonBorderBrushPressed" })
        {
            button.Resources[key] = clear;
        }

        button.Click += (_, _) => select();
        Motion.PressScale(button);
        ToolTipService.SetToolTip(button, T("范围（Shift+Tab 切换）"));
        AutomationProperties.SetName(button, T("范围：{0}", title));
        return button;
    }

    private static void StyleCapsule(Button button, bool on)
    {
        if (button.Content is not Grid { Children: [Border fill, TextBlock text] })
        {
            return;
        }

        SpeakSelected(button, on);
        var accent = Theme.AccentColor;
        fill.Background = new SolidColorBrush(Theme.Argb(41, accent.R, accent.G, accent.B));
        if (button.IsLoaded)
        {
            Motion.FadeAlong(fill, on ? 1f : 0f, MotionCurve.Snap);
        }
        else
        {
            ElementCompositionPreview.GetElementVisual(fill).Opacity = on ? 1f : 0f;
        }

        Motion.InkTo(text, on ? new SolidColorBrush(Theme.AccentTextColor) : Theme.SecondaryText(), MotionCurve.Snap);
    }

    /// <summary>分组标题：24 高、11 semibold tertiary，缩进 10（行内边距）、贴底留 2。</summary>
    private static FrameworkElement Header(string title)
    {
        var host = new Grid { Height = HistoryListLayout.HeaderHeight, IsHitTestVisible = false, Tag = title };
        host.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 11,
            FontWeight = FontWeights.SemiBold,
            Foreground = Theme.TertiaryText(),
            VerticalAlignment = VerticalAlignment.Bottom,
            Margin = new Thickness(10, 0, 0, 2),
        });
        AutomationProperties.SetHeadingLevel(host, Microsoft.UI.Xaml.Automation.Peers.AutomationHeadingLevel.Level2);
        AutomationProperties.SetName(host, title);
        return host;
    }

    /// <summary>压成一行：连着的空白（换行、缩进）并成一个空格；只取前 200 字，长文不必整段扫（mac HistoryRow.oneLine）。</summary>
    private static string OneLine(string text)
        => string.Join(' ', (text.Length <= 200 ? text : text[..200]).Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries));
}
