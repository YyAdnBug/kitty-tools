// 剪贴板面板里浮起的菜单（照 mac Shell/ActionMenu.swift）：Tab 的筛选面板和 Ctrl+K 的操作面板都是它；启动器的 Ctrl+K 也用它（PLAN-v9-launcher D2）。
// 画在面板自己里面（不是系统菜单：焦点一直留在搜索框，搜索框这时用来过滤条目）。宽 260、内缩 5、材质底 + 发丝线（PLAN-v39 照 mac 对齐）；
// 行 28：[勾选列 12] 图标 12（主文字色；来源程序是它 16 的图标）+ 名字 14 ⋯ 说明 12 tertiary + 键位 12 medium secondary 的纯字 / ›；勾着的是品牌粉 ✓，
// 危险项的图标和名字用危险色，节和节之间一条发丝线；有子列表的行尾一个 ›，进去后顶上一行「‹ 标题」。
// ↑↓ 选、Enter 执行（子列表行是进去）、→ 进子列表、过滤词为空时 ← 回上一级；鼠标真的动了、指到哪行选哪行，点击执行。
using System.Numerics;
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
using Windows.UI;

namespace KittyTools;

/// <summary>
/// 菜单里的一项。Submenu / LoadSubmenu 有一个时是「进去」；Run 为空的是不能点的说明行。
/// LoadSubmenu：真进去了（或右键菜单画这个子菜单）才算的子列表（PLAN-v40 C8，mac ActionMenu.Item 的 lazySubmenu：剪贴板「转换 ›」要把每一项真转一遍）；
/// 有没有子列表一律问 HasSubmenu，别为了判断去取它。
/// IconExe：来源程序的路径，有就画它的图标、取不到时照旧是 Glyph（mac ActionMenu.Item.image，剪贴板筛选面板的来源）。
/// </summary>
internal sealed record PaletteItem(
    string Title,
    string Glyph,
    int Section,
    Action? Run,
    string? Shortcut = null,
    bool Checked = false,
    bool Danger = false,
    IReadOnlyList<PaletteItem>? Submenu = null,
    string? Detail = null,
    Func<IReadOnlyList<PaletteItem>>? LoadSubmenu = null,
    string? IconExe = null)
{
    public bool HasSubmenu => Submenu is not null || LoadSubmenu is not null;

    /// <summary>子列表的项（现取：LoadSubmenu 每次都调，缓存由给的那一方管）。</summary>
    public IReadOnlyList<PaletteItem> SubmenuItems() => Submenu ?? LoadSubmenu?.Invoke() ?? Array.Empty<PaletteItem>();
}

internal sealed partial class ClipPalette : Grid
{
    public const double RowHeight = PaletteLayout.RowHeight;

    /// <summary>最多露出 8.5 行（看得出下面还有）；这一次实际多高看 PaletteLayout.Height。</summary>
    public const double MaxListHeight = PaletteLayout.MaxHeight;

    private readonly StackPanel _rows = new();
    private readonly ScrollViewer _scroll;
    private IReadOnlyList<PaletteItem> _root = Array.Empty<PaletteItem>();
    private PaletteItem? _parent;

    /// <summary>进去的那个子列表的项（进去那一刻取一次）。</summary>
    private IReadOnlyList<PaletteItem> _parentItems = Array.Empty<PaletteItem>();
    private List<PaletteItem> _shown = new();
    /// <summary>当前这一级每一项的行（下标同 _shown）：悬停 / ↑↓ 只换底色，不重建，免得按下和松开落在两个不同的元素上。</summary>
    private readonly List<Grid> _rowViews = new();

    /// <summary>每一项从滚动区里多高开始（打头的分节线算在里面）：键盘选到它时连线一起露出来（mac 把线和行包成一个视图）。</summary>
    private readonly List<double> _rowTops = new();

    /// <summary>鼠标上一次在窗口里的位置：没动过的不算指过去（菜单刚好盖到鼠标上、行从鼠标底下滚过去）。</summary>
    private Windows.Foundation.Point? _pointerAt;
    private string _filter = string.Empty;
    private int _selected;

    public ClipPalette()
    {
        // mac 宽 260、上下内缩 5（左右的 5 在滚动区里面，滚动条贴菜单右边）、regularMaterial 底 + 发丝线（PLAN-v39 对齐，原来 300 / 6 / 不透明）
        Width = 260;
        Padding = new Thickness(0, 5, 0, 5);
        CornerRadius = Theme.Corner("Kitty.Corner.Card");
        Background = Surface();
        BorderBrush = Theme.Brush("Kitty.Hairline", Color.FromArgb(20, 0, 0, 0));
        BorderThickness = new Thickness(1);
        Visibility = Visibility.Collapsed;
        _rows.Padding = new Thickness(5, 0, 5, 0);
        _scroll = new ScrollViewer
        {
            Content = _rows,
            MaxHeight = MaxListHeight,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            // 进出子列表那一会儿外框比它高：贴着上面，不居中
            VerticalAlignment = VerticalAlignment.Top,
            IsTabStop = false,
        };
        // 子列表顶上的「‹ 标题」在滚动区外面（mac headerRow），滚动时不会被滚走
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        Children.Add(_header);
        SetRow(_scroll, 1);
        Children.Add(_scroll);
        Scrim.Children.Add(_shadow);
        LayoutUpdated += (_, _) =>
        {
            if (_open)
            {
                _shadow.Follow(this);
            }
        };
        AutomationProperties.SetName(this, T("菜单"));
        Scrim.Tapped += (_, args) =>
        {
            args.Handled = true;
            Close();
        };
        Scrim.RightTapped += (_, args) =>
        {
            args.Handled = true;
            Close();
        };
    }

    /// <summary>开着（关的时候先算关了、再淡出 0.10 s 才真的收起，mac removal opacity fadeOut）。</summary>
    public bool IsOpen => _open;

    private bool _open;
    private Microsoft.UI.Dispatching.DispatcherQueueTimer? _hideTimer;

    /// <summary>子列表顶上的「‹ 标题」那一行和它下面的发丝线（滚动区外面）。</summary>
    private readonly StackPanel _header = new() { Padding = new Thickness(5, 0, 5, 0) };

    /// <summary>浮起的阴影：画在 Scrim 里，每次布局跟着菜单挪。</summary>
    private readonly FloatingShadow _shadow = new();

    /// <summary>
    /// 底：应用内的亚克力（WinUI 3 的 AcrylicBrush 只模糊窗口里垫在下面的内容 = mac 的 regularMaterial；数照 Fluent 的 AcrylicInAppFillColorDefault），
    /// 高对比度时实色（Kitty.CardSolid 映射到系统色）。每次打开按当时的深浅色重设；剪贴板的对话框也用它。
    /// </summary>
    internal static Brush Surface()
        => Theme.IsHighContrast
            ? Theme.Brush("Kitty.CardSolid", Color.FromArgb(255, 251, 251, 251))
            : new AcrylicBrush
            {
                TintColor = Theme.Value(0xFCFCFC, 0x2C2C2C),
                TintOpacity = Theme.EffectiveTheme == ElementTheme.Dark ? 0.15 : 0,
                TintLuminosityOpacity = Theme.EffectiveTheme == ElementTheme.Dark ? 0.96 : 0.85,
                FallbackColor = Theme.Value(0xF9F9F9, 0x2C2C2C),
            };

    /// <summary>
    /// 菜单开着时垫在菜单和列表之间的透明层（宿主把它放在菜单下面、盖满列表区）：点到菜单外面只关菜单，
    /// 不落到后面的条目上（mac：同系统菜单；2026-10-28 用户报剪贴板的操作菜单点击穿透）。开关由菜单自己管。
    /// </summary>
    public Grid Scrim { get; } = new()
    {
        Background = new SolidColorBrush(Colors.Transparent),
        Visibility = Visibility.Collapsed,
    };

    /// <summary>在子列表里（← / Esc 先回第一级）。</summary>
    public bool InSubmenu => _parent is not null;

    /// <summary>进了哪个子列表（它那一行的名字）；第一级是 null。宿主照它换搜索框的占位（mac「搜索转换」）。</summary>
    public string? SubmenuTitle => _parent?.Title;

    /// <summary>过滤后一行不剩时那句（参数是子列表的名字，第一级是 null；给 null = 默认的「没有匹配的条目」）：剪贴板「转换 ›」里是「没有匹配的转换」（mac actionsEmptyText）。</summary>
    public Func<string?, string?>? EmptyTextFor { get; set; }

    /// <summary>这一次是哪种菜单（"filter" / "actions" / "groups"）。</summary>
    public string Kind { get; private set; } = string.Empty;

    public event Action? Closed;

    public void Open(string kind, IReadOnlyList<PaletteItem> items, string? enterSubmenuTitle = null)
    {
        Kind = kind;
        _root = items;
        _parent = enterSubmenuTitle is null ? null : items.FirstOrDefault(item => item.Title == enterSubmenuTitle && item.HasSubmenu);
        _parentItems = _parent?.SubmenuItems() ?? Array.Empty<PaletteItem>();
        _filter = string.Empty;
        _selected = 0;
        _pointerAt = null;
        Background = Surface();
        _open = true;
        _hideTimer?.Stop();
        IsHitTestVisible = true;
        Scrim.IsHitTestVisible = true;
        Visibility = Visibility.Visible;
        Scrim.Visibility = Visibility.Visible;
        Render();
        Ui.ScrollHome.Reset(_scroll);
        AnimateIn();
    }

    /// <summary>
    /// 出现：从锚着的那个角 0.92 → 1 放大 + 淡入，snap 弹簧（mac ActionMenu.appear：⌘K 锚在右下、筛选面板左上；卡片样式三个都锚在上面）。
    /// 锚哪个角看宿主给的对齐（右对齐 = 右边、下对齐 = 下边）。系统关了动画效果时只淡入（mac reduceMotion）。
    /// </summary>
    private void AnimateIn()
    {
        // 先排好版：锚点要这一次的宽高
        UpdateLayout();
        Motion.Grow(
            this, 0.92f, MotionCurve.Snap,
            anchorX: HorizontalAlignment == HorizontalAlignment.Right ? 1 : 0, anchorY: VerticalAlignment == VerticalAlignment.Bottom ? 1 : 0);
        ApplyShadow(1f);
    }

    /// <summary>阴影跟到菜单现在的位置，和菜单一起淡入淡出。</summary>
    private void ApplyShadow(float opacity)
    {
        _shadow.Follow(this);
        Motion.Fade(_shadow, opacity, opacity > 0 ? MotionCurves.FadeInSeconds : MotionCurves.FadeOutSeconds);
    }

    /// <summary>条目变了（比如收藏夹多了一个）：照现在这一级重画，选中的位置不动。</summary>
    public void Replace(IReadOnlyList<PaletteItem> items)
    {
        var parentTitle = _parent?.Title;
        _root = items;
        _parent = parentTitle is null ? null : items.FirstOrDefault(item => item.Title == parentTitle && item.HasSubmenu);
        _parentItems = _parent?.SubmenuItems() ?? Array.Empty<PaletteItem>();
        Render();
    }

    public void Close()
    {
        if (!_open)
        {
            return;
        }

        // 菜单关了（执行了、Esc）：排着要念的那一行不念了（PLAN-v30 §3）
        ScreenReader.Cancel();

        // 马上算关了（点不到、键盘不归它），画面淡出 0.10 s 再收起（mac removal：opacity fadeOut）；这期间又打开就接着用
        _open = false;
        IsHitTestVisible = false;
        Scrim.IsHitTestVisible = false;
        _parent = null;
        Motion.Fade(this, 0f, MotionCurves.FadeOutSeconds);
        ApplyShadow(0f);
        _hideTimer ??= CreateHideTimer();
        _hideTimer.Stop();
        _hideTimer.Start();
        Closed?.Invoke();
    }

    private Microsoft.UI.Dispatching.DispatcherQueueTimer CreateHideTimer()
    {
        var timer = DispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromSeconds(MotionCurves.FadeOutSeconds);
        timer.IsRepeating = false;
        timer.Tick += (_, _) =>
        {
            if (!_open)
            {
                Visibility = Visibility.Collapsed;
                Scrim.Visibility = Visibility.Collapsed;
            }
        };
        return timer;
    }

    /// <summary>
    /// 搜索框里的字（菜单开着时它是过滤词）；按名字和拼音首字母、全拼过滤当前这一级。字没变就不动（TextChanged 是之后才发的：
    /// 进出子列表时清空过滤词的那一下，到这里时子列表已经画好、选中也定了）。
    /// </summary>
    public void SetFilter(string text)
    {
        var filter = text.Trim();
        if (filter == _filter)
        {
            return;
        }

        _filter = filter;
        _selected = 0;
        Render();
        Ui.ScrollHome.Reset(_scroll);
    }

    public void Move(int delta)
    {
        var count = _shown.Count;
        if (count == 0)
        {
            return;
        }

        var next = _selected;
        for (var step = 0; step < count; step++)
        {
            next = (next + delta + count) % count;
            if (_shown[next].Run is not null || _shown[next].HasSubmenu)
            {
                break;
            }
        }

        _selected = next;
        ApplySelection(bringIntoView: true);
        // 焦点一直在搜索框：读屏开着时说出这一行（标题，说明；带子列表的加「子菜单」、勾着的加「已选中」；PLAN-v30 §3，mac ActionMenu.announce）
        var item = _shown[next];
        ScreenReader.AnnounceSettled(this, () => item.Title,
            () => SelectionAnnouncement.MenuDetail(item.Detail, item.HasSubmenu, item.Checked));
    }

    /// <summary>屏上逐帧自检（MotionScreenProbe）：选中这一级里叫这个名字的那一行；没有就不动。</summary>
    internal bool SelectForProbe(string title)
    {
        var index = _shown.FindIndex(item => item.Title == title);
        if (index < 0)
        {
            return false;
        }

        _selected = index;
        ApplySelection(bringIntoView: true);
        return true;
    }

    /// <summary>Enter：执行选中的（菜单先自己关掉；子列表行是进去）。返回 false = 没有能执行的行（一条都没搜到、选中的只是一行说明），宿主响一声（mac runSelectedAction）。</summary>
    public bool Activate()
    {
        if (_selected < 0 || _selected >= _shown.Count)
        {
            return false;
        }

        var item = _shown[_selected];
        if (item.HasSubmenu)
        {
            Enter(item);
            return true;
        }

        if (item.Run is not { } run)
        {
            return false;
        }

        Close();
        run();
        return true;
    }

    /// <summary>→：选中行有子列表就进去。</summary>
    public bool EnterSelected()
    {
        if (_selected >= 0 && _selected < _shown.Count && _shown[_selected].HasSubmenu)
        {
            Enter(_shown[_selected]);
            return true;
        }

        return false;
    }

    /// <summary>← / Esc：从子列表回第一级，选中进去的那一行。</summary>
    public bool Back()
    {
        if (_parent is not { } parent)
        {
            return false;
        }

        var from = ActualHeight;
        _parent = null;
        _filter = string.Empty;
        FilterReset?.Invoke();
        // 「‹ 标题」原地淡出去，下面的行当场换（mac 的滚动区不跟进出子列表那条弹簧）
        var title = new StackPanel { Padding = _header.Padding, IsHitTestVisible = false, VerticalAlignment = VerticalAlignment.Top };
        foreach (var part in _header.Children.ToList())
        {
            _header.Children.Remove(part);
            title.Children.Add(part);
        }

        SpokenGroup.Silence(title);
        SetRowSpan(title, 2);
        Children.Add(title);
        Motion.FadeTo(title, 0f, MotionCurve.Settle, () => Children.Remove(title));
        Render();
        _selected = Math.Max(0, _shown.IndexOf(parent));
        // 进去的那一行可能在下面：滚到看得见（mac）
        UpdateLayout();
        ApplySelection(bringIntoView: true);
        Resize(from);
        return true;
    }

    /// <summary>进出子列表：外框的高沿 settle 从原来的走到这一级的（mac ActionMenu .animation(settle, value: header != nil)）；打字过滤当场换。</summary>
    private void Resize(double from)
        => Motion.HeightFrom(
            this, from,
            _scroll.MaxHeight + (InSubmenu ? RowHeight + PaletteLayout.LineHeight : 0) + Padding.Top + Padding.Bottom + BorderThickness.Top + BorderThickness.Bottom,
            MotionCurve.Settle);

    /// <summary>进出子列表时过滤词清空（搜索框跟着清）。</summary>
    public event Action? FilterReset;

    private void Enter(PaletteItem item)
    {
        var from = ActualHeight;
        _parent = item;
        _parentItems = item.SubmenuItems();
        _filter = string.Empty;
        _selected = 0;
        FilterReset?.Invoke();
        Render();
        Ui.ScrollHome.Reset(_scroll);
        Motion.FadeUp(_header, MotionCurve.Settle);
        Resize(from);
    }

    private void Render()
    {
        var level = _parent is null ? _root : _parentItems;
        _shown = level.Where(item => Matches(item, _filter)).ToList();
        if (_selected >= _shown.Count)
        {
            _selected = Math.Max(0, _shown.Count - 1);
        }

        if (_shown.Count > 0 && _shown[_selected].Run is null && !_shown[_selected].HasSubmenu)
        {
            _selected = Math.Max(0, _shown.FindIndex(item => item.Run is not null || item.HasSubmenu));
        }

        _rows.Children.Clear();
        _rowViews.Clear();
        _rowTops.Clear();
        _header.Children.Clear();
        if (_parent is { } parent)
        {
            var back = HeaderRow(parent.Title);
            back.Tapped += (_, args) =>
            {
                args.Handled = true;
                Back();
            };
            _header.Children.Add(back);
            _header.Children.Add(Separator());
        }

        _scroll.MaxHeight = PaletteLayout.Height(_shown.Select(item => item.Section).ToList(), header: _parent is not null);

        // 这一级里有能勾的（筛选面板、收藏夹列表，或者哪一项勾着）：每行前面留 12 的勾选列（mac checkable）；
        // 「移到收藏夹 ›」一个都没勾时也留，不然勾上一个再打开整列往右缩
        var checkable = Kind == "filter" || Kind == "groups" || _parent?.Title == T("移到收藏夹") || level.Any(item => item.Checked);

        var lastSection = int.MinValue;
        var top = 0.0;
        for (var index = 0; index < _shown.Count; index++)
        {
            var item = _shown[index];
            _rowTops.Add(top);
            top += RowHeight;
            if (lastSection != int.MinValue && item.Section != lastSection)
            {
                _rows.Children.Add(Separator());
                top += PaletteLayout.LineHeight;
            }

            lastSection = item.Section;
            var row = Row(item, index == _selected, checkable, XamlRoot?.RasterizationScale ?? 1);
            var at = index;
            row.PointerEntered += (_, args) => PointAt(at, args);
            row.PointerMoved += (_, args) => PointAt(at, args);
            row.Tapped += (_, args) =>
            {
                args.Handled = true;
                _selected = at;
                Activate();
            };
            _rows.Children.Add(row);
            _rowViews.Add(row);
        }

        if (_shown.Count == 0)
        {
            // 空结果按是什么菜单说（mac ClipBar.actionsEmptyText）：居中、一行高
            _rows.Children.Add(new TextBlock
            {
                // 宿主给的先用（块 2 的「转换 ›」：没有匹配的转换，PLAN-v40），没给按菜单说
                Text = EmptyTextFor?.Invoke(_parent?.Title) ?? EmptyText,
                FontSize = 12,
                Foreground = Theme.SecondaryText(),
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                Padding = new Thickness(0, 4, 0, 4),
                MinHeight = RowHeight,
            });
        }
    }

    private string EmptyText
        => _parent is { } parent
            // 子列表：「移到收藏夹 ›」；块 2 的「转换 ›」由宿主的 EmptyTextFor 给（PLAN-v40）
            ? parent.Title == T("移到收藏夹") ? T("没有匹配的收藏夹") : T("没有匹配的操作")
            : Kind switch
            {
                "filter" => T("没有匹配的筛选"),
                "groups" => T("没有匹配的收藏夹"),
                _ => T("没有匹配的操作"),
            };

    /// <summary>
    /// 过滤（mac ActionMenu.filter）：标题（名字和拼音首字母、全拼）、说明（打「来源」列出全部来源那几行）、英文界面里标题的中文原文
    /// （mac item.original：英文界面里打中文、拼音也找得到）。
    /// </summary>
    private static bool Matches(PaletteItem item, string filter)
        => filter.Length == 0 ||
           Search.MatchesTitle(item.Title, filter) ||
           (item.Detail is { } detail && Search.MatchesTitle(detail, filter)) ||
           (Original(item.Title) is { } original && Search.MatchesTitle(original, filter));

    /// <summary>英文界面里一个显示的标题对应的中文原文（按英文表反查，第一次用时建；中文界面不用）。</summary>
    private static string? Original(string shown)
    {
        if (!L10n.IsEnglish)
        {
            return null;
        }

        if (_originals is null)
        {
            // ponytail: 整张英文表反过来存一份（几千条字符串），只在英文界面开过菜单后才建
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var (_, entries) in L10nTable.Parts())
            {
                foreach (var (key, english) in entries)
                {
                    map.TryAdd(english, key);
                }
            }

            _originals = map;
        }

        return _originals.TryGetValue(shown, out var chinese) ? chinese : null;
    }

    private static Dictionary<string, string>? _originals;

    /// <summary>节和节之间一条发丝线（左右 8、上下 4）。</summary>
    private static Border Separator() => new()
    {
        Height = 1,
        Margin = new Thickness(8, 4, 8, 4),
        Background = Theme.Brush("Kitty.Hairline", Color.FromArgb(20, 0, 0, 0)),
    };

    /// <summary>子列表顶上的「‹ 标题」（mac headerRow）：11 semibold 的 ‹ + 12 semibold 次要色的标题，点一下回上一级（← / Esc 同样）。</summary>
    private static Grid HeaderRow(string title)
    {
        var grid = new Grid { Height = RowHeight, Padding = new Thickness(8, 0, 8, 0), Background = new SolidColorBrush(Colors.Transparent) };
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        row.Children.Add(new FontIcon { Glyph = Glyphs.ChevronLeft, FontSize = 11, Foreground = Theme.SecondaryText(), VerticalAlignment = VerticalAlignment.Center });
        row.Children.Add(new TextBlock
        {
            Text = title,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = Theme.SecondaryText(),
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        });
        grid.Children.Add(row);
        AutomationProperties.SetName(grid, T("返回上一级：{0}", title));
        return grid;
    }

    /// <summary>鼠标到了第 at 行：真的动过才跟着选（mac HoverTracker：鼠标不动时不报）；不跟着滚，不然行从鼠标底下跑掉、一路滚到底。</summary>
    private void PointAt(int at, PointerRoutedEventArgs args)
    {
        var point = args.GetCurrentPoint(null).Position;
        var moved = _pointerAt is { } last && last != point;
        _pointerAt = point;
        if (moved && _selected != at)
        {
            _selected = at;
            ApplySelection(bringIntoView: false);
        }
    }

    /// <summary>选中的那行换成 Fill.Selected，其余透明（读屏状态跟着换）。</summary>
    private void ApplySelection(bool bringIntoView)
    {
        for (var index = 0; index < _rowViews.Count; index++)
        {
            var selected = index == _selected;
            _rowViews[index].Background = selected
                ? Theme.Brush("Kitty.Fill.Selected", Color.FromArgb(18, 0, 0, 0))
                : new SolidColorBrush(Colors.Transparent);
            AutomationProperties.SetItemStatus(_rowViews[index], selected ? T("已选中") : string.Empty);
        }

        if (bringIntoView && _selected >= 0 && _selected < _rowTops.Count)
        {
            // 打头的分节线和它一起露出来；不等排版（外框的高可能正在动画里变）
            var top = _rowTops[_selected];
            var bottom = _selected + 1 < _rowTops.Count ? _rowTops[_selected + 1] : top + _rowViews[_selected].Height + (IsSectionHead(_selected) ? PaletteLayout.LineHeight : 0);
            var viewport = _scroll.MaxHeight;
            if (top < _scroll.VerticalOffset)
            {
                _scroll.ChangeView(null, top, null, disableAnimation: true);
            }
            else if (bottom > _scroll.VerticalOffset + viewport)
            {
                _scroll.ChangeView(null, bottom - viewport, null, disableAnimation: true);
            }
        }
    }

    private bool IsSectionHead(int index) => index > 0 && _shown[index - 1].Section != _shown[index].Section;

    private static Grid Row(PaletteItem item, bool selected, bool checkable, double scale)
    {
        var enabled = item.Run is not null || item.HasSubmenu;
        var grid = new Grid
        {
            Height = RowHeight,
            Padding = new Thickness(8, 0, 8, 0),
            ColumnSpacing = 8,
            CornerRadius = Theme.Corner("Kitty.Corner.Control"),
            Background = selected ? Theme.Brush("Kitty.Fill.Selected", Color.FromArgb(18, 0, 0, 0)) : new SolidColorBrush(Colors.Transparent),
            // 不能点的说明行（mac Style.disabledOpacity）
            Opacity = enabled ? 1 : 0.35,
        };
        // [勾选 12] [图标 16] 名字 ⋯ [说明] [键位 / ›]
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = checkable ? new GridLength(12) : new GridLength(0) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        if (!checkable)
        {
            // 勾选列 0 宽时它后面那份 8 的间距照样算：左内边距让掉 8，图标照旧从 8 起
            grid.Padding = new Thickness(0, 0, 8, 0);
        }

        // 危险的行只染图标和名字（mac ink）；说明和键位照旧
        var danger = item.Danger ? Theme.Brush("Kitty.Danger", Theme.Value(0xFF3B30, 0xFF453A)) : null;
        if (item.Checked)
        {
            var check = new FontIcon
            {
                Glyph = Glyphs.Check,
                FontSize = 11,
                Foreground = new SolidColorBrush(Theme.AccentTextColor),
                VerticalAlignment = VerticalAlignment.Center,
            };
            grid.Children.Add(check);
        }

        // 功能图标是一串路径（启动器里「剪贴板」「菜单项」「提醒」这些行的第一项），FontIcon 会把它当字画出来：和色块里的符号走同一个
        var icon = KindTile.Symbol(item.Glyph, 24, (danger ?? Theme.PrimaryText()) is SolidColorBrush ink ? ink.Color : ClipLensView.Ink);
        Grid.SetColumn(icon, 1);
        grid.Children.Add(icon);
        if (ClipIcons.HasAppIcon(item.IconExe))
        {
            var app = new Image { Width = 16, Height = 16, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
            void Show(ImageSource image)
            {
                app.Source = image;
                app.Visibility = Visibility.Visible;
                icon.Visibility = Visibility.Collapsed;
            }

            if (ClipIcons.AppIcon(item.IconExe, scale, Show) is { } cached)
            {
                Show(cached);
            }

            Grid.SetColumn(app, 1);
            grid.Children.Add(app);
        }

        var title = new TextBlock
        {
            Text = item.Title,
            FontSize = 13,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (danger is not null)
        {
            title.Foreground = danger;
        }

        Grid.SetColumn(title, 2);
        grid.Children.Add(title);
        // 说明（12 tertiary：启动器计算结果「复制十六进制」要复制的值、「来源 42」）和键位 / › 都显示（mac 两样都画）
        if (item.Detail is { } detail)
        {
            var text = new TextBlock
            {
                Text = detail,
                FontSize = 12,
                Foreground = Theme.TertiaryText(),
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 120,
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(text, 3);
            grid.Children.Add(text);
        }

        FrameworkElement? trailing = item.HasSubmenu
            ? new FontIcon { Glyph = Glyphs.ChevronRight, FontSize = 10, Foreground = Theme.SecondaryText() }
            : item.Shortcut is { } shortcut
                // 键位是纯字（mac medium secondary），不画键帽
                ? new TextBlock { Text = shortcut, FontSize = 12, FontWeight = FontWeights.Medium, Foreground = Theme.SecondaryText() }
                : null;
        if (trailing is not null)
        {
            trailing.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(trailing, 4);
            grid.Children.Add(trailing);
        }

        AutomationProperties.SetName(grid, item.Shortcut is null ? item.Title : $"{item.Title}，{item.Shortcut}");
        // 带子列表的行（移到收藏夹 ›、转换 ›）：读屏多念一句怎么用（mac accessibilityHint，块 2 PLAN-v40 R200 加的，原样收进来）
        if (item.HasSubmenu)
        {
            AutomationProperties.SetHelpText(grid, T("打开子列表"));
        }

        if (selected)
        {
            AutomationProperties.SetItemStatus(grid, T("已选中"));
        }

        return grid;
    }
}
