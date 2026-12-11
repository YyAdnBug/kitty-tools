// 剪贴板面板里浮起的菜单（照 mac Shell/ActionMenu.swift）：Tab 的筛选面板和 Ctrl+K 的操作面板都是它；启动器的 Ctrl+K 也用它（PLAN-v9-launcher D2）。
// 画在面板自己里面（不是系统菜单：焦点一直留在搜索框，搜索框这时用来过滤条目）。宽 260、内缩 5、材质底 + 发丝线（PLAN-v39 照 mac 对齐）；
// 行 28：[勾选列 12] 图标 12（主文字色）+ 名字 13 ⋯ 说明 11 tertiary + 键位 11 medium secondary 的纯字 / ›；勾着的是品牌粉 ✓，
// 危险项的图标和名字用危险色，节和节之间一条发丝线；有子列表的行尾一个 ›，进去后顶上一行「‹ 标题」。
// ↑↓ 选、Enter 执行（子列表行是进去）、→ 进子列表、过滤词为空时 ← 回上一级；鼠标悬停选中、点击执行。
using KittyTools.Core;
using KittyTools.Ui;
using Microsoft.UI;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.UI;

namespace KittyTools;

/// <summary>菜单里的一项。Submenu 不为空时是「进去」；Run 为空的是不能点的说明行。</summary>
internal sealed record PaletteItem(
    string Title,
    string Glyph,
    int Section,
    Action? Run,
    string? Shortcut = null,
    bool Checked = false,
    bool Danger = false,
    IReadOnlyList<PaletteItem>? Submenu = null,
    string? Detail = null);

internal sealed partial class ClipPalette : Grid
{
    public const double RowHeight = 28;

    /// <summary>最多露出 8.5 行（看得出下面还有）。</summary>
    public const double MaxListHeight = RowHeight * 8.5;

    private readonly StackPanel _rows = new();
    private readonly ScrollViewer _scroll;
    private IReadOnlyList<PaletteItem> _root = Array.Empty<PaletteItem>();
    private PaletteItem? _parent;
    private List<PaletteItem> _shown = new();
    /// <summary>当前这一级每一项的行（下标同 _shown）：悬停 / ↑↓ 只换底色，不重建，免得按下和松开落在两个不同的元素上。</summary>
    private readonly List<Grid> _rowViews = new();
    private string _filter = string.Empty;
    private int _selected;

    public ClipPalette()
    {
        // mac 宽 260、上下内缩 5（左右的 5 在滚动区里面，滚动条贴菜单右边）、regularMaterial 底 + 发丝线（PLAN-v39 对齐，原来 300 / 6 / 不透明）
        Width = 260;
        Padding = new Thickness(0, 5, 0, 5);
        CornerRadius = Theme.Corner("Kitty.Corner.Card");
        ApplySurface();
        BorderBrush = Theme.Brush("Kitty.Hairline", Color.FromArgb(20, 0, 0, 0));
        BorderThickness = new Thickness(1);
        Visibility = Visibility.Collapsed;
        // 不用 ThemeShadow + Translation Z：菜单浮在列表上时它可能让点击落到后面的条目上（2026-10-28 用户报点菜单穿透）；
        // 边上一条发丝线就分得开层次（mac 另有浮起阴影 0.25 / 18 / 8，MAC-DIFF 记着）。
        _rows.Padding = new Thickness(5, 0, 5, 0);
        _scroll = new ScrollViewer
        {
            Content = _rows,
            MaxHeight = MaxListHeight,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            IsTabStop = false,
        };
        Children.Add(_scroll);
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

    public bool IsOpen => Visibility == Visibility.Visible;

    /// <summary>
    /// 底：应用内的亚克力（WinUI 3 的 AcrylicBrush 只模糊窗口里垫在下面的内容 = mac 的 regularMaterial；数照 Fluent 的 AcrylicInAppFillColorDefault），
    /// 高对比度时实色（Kitty.CardSolid 映射到系统色）。每次打开按当时的深浅色重设。
    /// </summary>
    private void ApplySurface()
        => Background = Theme.IsHighContrast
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
        _parent = enterSubmenuTitle is null ? null : items.FirstOrDefault(item => item.Title == enterSubmenuTitle && item.Submenu is not null);
        _filter = string.Empty;
        _selected = 0;
        ApplySurface();
        Visibility = Visibility.Visible;
        Scrim.Visibility = Visibility.Visible;
        Render();
        Motion.Entrance(this, MotionCurve.Settle, rise: Kind == "filter" ? -6 : 6);
    }

    /// <summary>条目变了（比如收藏夹多了一个）：照现在这一级重画，选中的位置不动。</summary>
    public void Replace(IReadOnlyList<PaletteItem> items)
    {
        var parentTitle = _parent?.Title;
        _root = items;
        _parent = parentTitle is null ? null : items.FirstOrDefault(item => item.Title == parentTitle && item.Submenu is not null);
        Render();
    }

    public void Close()
    {
        if (!IsOpen)
        {
            return;
        }

        // 菜单关了（执行了、Esc）：排着要念的那一行不念了（PLAN-v30 §3）
        ScreenReader.Cancel();

        Visibility = Visibility.Collapsed;
        Scrim.Visibility = Visibility.Collapsed;
        _parent = null;
        Closed?.Invoke();
    }

    /// <summary>搜索框里的字（菜单开着时它是过滤词）；按名字和拼音首字母、全拼过滤当前这一级。</summary>
    public void SetFilter(string text)
    {
        _filter = text.Trim();
        _selected = 0;
        Render();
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
            if (_shown[next].Run is not null || _shown[next].Submenu is not null)
            {
                break;
            }
        }

        _selected = next;
        ApplySelection(bringIntoView: true);
        // 焦点一直在搜索框：读屏开着时说出这一行（标题，说明；带子列表的加「子菜单」、勾着的加「已选中」；PLAN-v30 §3，mac ActionMenu.announce）
        var item = _shown[next];
        ScreenReader.AnnounceSettled(this, () => item.Title,
            () => SelectionAnnouncement.MenuDetail(item.Detail, item.Submenu is not null, item.Checked));
    }

    /// <summary>Enter：执行选中的（子列表行是进去）。返回有没有执行一个动作（执行了菜单自己关掉）。</summary>
    public bool Activate()
    {
        if (_selected < 0 || _selected >= _shown.Count)
        {
            return false;
        }

        var item = _shown[_selected];
        if (item.Submenu is not null)
        {
            Enter(item);
            return false;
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
        if (_selected >= 0 && _selected < _shown.Count && _shown[_selected].Submenu is not null)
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

        _parent = null;
        _filter = string.Empty;
        FilterReset?.Invoke();
        Render();
        _selected = Math.Max(0, _shown.IndexOf(parent));
        Render();
        return true;
    }

    /// <summary>进出子列表时过滤词清空（搜索框跟着清）。</summary>
    public event Action? FilterReset;

    private void Enter(PaletteItem item)
    {
        _parent = item;
        _filter = string.Empty;
        _selected = 0;
        FilterReset?.Invoke();
        Render();
    }

    private void Render()
    {
        var level = _parent?.Submenu ?? _root;
        _shown = level.Where(item => Search.MatchesTitle(item.Title, _filter)).ToList();
        if (_selected >= _shown.Count)
        {
            _selected = Math.Max(0, _shown.Count - 1);
        }

        if (_shown.Count > 0 && _shown[_selected].Run is null && _shown[_selected].Submenu is null)
        {
            _selected = Math.Max(0, _shown.FindIndex(item => item.Run is not null || item.Submenu is not null));
        }

        _rows.Children.Clear();
        _rowViews.Clear();
        if (_parent is { } parent)
        {
            var back = HeaderRow(parent.Title);
            back.Tapped += (_, args) =>
            {
                args.Handled = true;
                Back();
            };
            _rows.Children.Add(back);
            _rows.Children.Add(Separator());
        }

        // 这一级里有能勾的（筛选面板、收藏夹列表，或者哪一项勾着）：每行前面留 12 的勾选列（mac checkable）
        var checkable = Kind == "filter" || Kind == "groups" || level.Any(item => item.Checked);

        var lastSection = int.MinValue;
        for (var index = 0; index < _shown.Count; index++)
        {
            var item = _shown[index];
            if (lastSection != int.MinValue && item.Section != lastSection && _filter.Length == 0)
            {
                _rows.Children.Add(Separator());
            }

            lastSection = item.Section;
            var row = Row(item, index == _selected, checkable);
            var at = index;
            row.PointerEntered += (_, _) =>
            {
                if (_selected != at)
                {
                    _selected = at;
                    ApplySelection(bringIntoView: false);
                }
            };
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
            // 空结果按是什么菜单说（mac ClipBar.actionsEmptyText）：12 号、居中、一行高
            _rows.Children.Add(new TextBlock
            {
                // 宿主给的先用（块 2 的「转换 ›」：没有匹配的转换，PLAN-v40），没给按菜单说
                Text = EmptyTextFor?.Invoke(_parent?.Title) ?? EmptyText,
                FontSize = 12,
                Foreground = Theme.SecondaryText(),
                HorizontalAlignment = HorizontalAlignment.Center,
                TextAlignment = TextAlignment.Center,
                Padding = new Thickness(0, 6, 0, 6),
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

        if (bringIntoView && _selected >= 0 && _selected < _rowViews.Count)
        {
            _rowViews[_selected].StartBringIntoView(new BringIntoViewOptions { AnimationDesired = false });
        }
    }

    private static Grid Row(PaletteItem item, bool selected, bool checkable)
    {
        var enabled = item.Run is not null || item.Submenu is not null;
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

        var icon = new FontIcon
        {
            Glyph = item.Glyph,
            FontSize = 12,
            Foreground = danger ?? Theme.PrimaryText(),
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(icon, 1);
        grid.Children.Add(icon);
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
        // 说明（11 tertiary：启动器计算结果「复制十六进制」要复制的值、「来源 42」）和键位 / › 都显示（mac 两样都画）
        if (item.Detail is { } detail)
        {
            var text = new TextBlock
            {
                Text = detail,
                FontSize = 11,
                Foreground = Theme.TertiaryText(),
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxWidth = 120,
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(text, 3);
            grid.Children.Add(text);
        }

        FrameworkElement? trailing = item.Submenu is not null
            ? new FontIcon { Glyph = Glyphs.ChevronRight, FontSize = 10, Foreground = Theme.SecondaryText() }
            : item.Shortcut is { } shortcut
                // 键位是纯字（mac 11 medium rounded secondary），不画键帽
                ? new TextBlock { Text = shortcut, FontSize = 11, FontWeight = FontWeights.Medium, Foreground = Theme.SecondaryText() }
                : null;
        if (trailing is not null)
        {
            trailing.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(trailing, 4);
            grid.Children.Add(trailing);
        }

        AutomationProperties.SetName(grid, item.Shortcut is null ? item.Title : $"{item.Title}，{item.Shortcut}");
        // 带子列表的行（移到收藏夹 ›、转换 ›）：读屏多念一句怎么用（mac accessibilityHint，块 2 PLAN-v40 R200 加的，原样收进来）
        if (item.Submenu is not null)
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
