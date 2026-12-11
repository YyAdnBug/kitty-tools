// 设置窗的外壳（PLAN-v44，2026-12-11 推翻 PLAN-v7 U6：照 mac 的 Settings/SettingsWindow.swift）：
// - 左边一整条侧栏（内容通到标题栏，顶上 48 留给拖动），搜索框在上，下面一行一页：20 的家族色块 + 页名；分组（中间两组带小标题、点了收起），
//   关着的功能挪进最底下默认收起的「已关闭（N）」，插件只有一行「插件」。选中块自己画：窗口在前台时强调色填充 + 强调色上的字，
//   不在前台时退成中性的浅灰（同 mac，在后台不喊人）；换页瞬时，不滑。↑↓ 在页之间走（同 mac List 的选中）。
// - 右边一栏：顶上 48 的工具栏（‹ 回上一层 + 页名，mac 窗口工具栏的样子；系统的三个钮在右上角），下面页头（钉住），再下面分组表单（滚）。
// - 「高级…」是盖在窗口上的表单（mac 的 sheet：宽 480、高 480，窗口矮时跟着矮；页头 + 表单 + 底栏左「恢复默认」右「完成」，Esc 关）。
// 窗口的三个系统钮、DWM 的圆角和阴影是系统画的，留着（MAC-DIFF）。
using System.Numerics;
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI.Input;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    /// <summary>侧栏宽（mac navigationSplitViewColumnWidth ideal 190，Windows 的字大一号多给 10）。</summary>
    private const double SidebarWidth = 200;

    /// <summary>顶上那一条（拖动窗口 + 工具栏）：同 Windows 的高标题栏，系统的三个钮也是这么高。</summary>
    private const double ToolbarHeight = 48;

    /// <summary>侧栏一页一行：行（按钮）、里面那块选中底、色块、页名、新功能的小圆点、页名（翻过的）。</summary>
    private readonly Dictionary<string, SidebarRow> _pageItems = new();

    private sealed record SidebarRow(Button Button, Border Highlight, FrameworkElement Tile, TextBlock Label, FrameworkElement Dot, string Title);

    /// <summary>侧栏的行都排在这里（搜索结果、组标题、页）。</summary>
    private StackPanel _sidebarRows = null!;

    private TextBlock _noMatch = null!;

    /// <summary>工具栏：‹ 和页名。</summary>
    private Button _back = null!;

    private TextBlock _toolbarTitle = null!;

    /// <summary>推进去的子页、详情页的名字：工具栏和窗口标题写它（mac 推进后 navigationTitle 是子页的）；null = 页名。</summary>
    private string? _titleOverride;

    /// <summary>‹ 点了做什么（这一页 SetBack 给的；null = 灰着）。</summary>
    private Action? _backAction;

    /// <summary>「高级…」表单那一层（盖在整扇窗口上）。</summary>
    private Grid _sheetLayer = null!;

    /// <summary>右边一栏（表单底色跟着深浅色换）。</summary>
    private Grid _form = null!;

    /// <summary>正在往「高级…」表单里建行（AddSubpageHeader 不画页头，只记从哪一行起跟着功能变灰）。</summary>
    private bool _buildingSheet;

    /// <summary>建外壳（构造函数里调一次）：侧栏、工具栏、页头那一栏、表单那一栏、「高级…」那一层、拖动条。</summary>
    private Grid BuildShell()
    {
        // ---- 右边一栏
        _back = new Button
        {
            Content = new FontIcon { Glyph = Glyphs.ChevronLeft, FontSize = 12 },
            Width = 32,
            Height = 28,
            Padding = new Thickness(0),
            CornerRadius = new CornerRadius(6),
            BorderThickness = new Thickness(0),
            IsEnabled = false,
            VerticalAlignment = VerticalAlignment.Center,
        };
        SettingsUi.Plain(_back, Theme.Brush("Kitty.Fill.Hover", Theme.Argb(10, 0, 0, 0)), Theme.Brush("Kitty.Fill.Selected", Theme.Argb(18, 0, 0, 0)));
        AutomationProperties.SetName(_back, T("返回"));
        ToolTipService.SetToolTip(_back, T("返回（Alt + ←）"));
        _back.Click += (_, _) => _backAction?.Invoke();
        _back.SizeChanged += (_, _) => UpdateTitleBarPassthrough();
        _toolbarTitle = new TextBlock
        {
            FontSize = 14,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1,
            IsHitTestVisible = false,
        };
        var toolbar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        toolbar.Children.Add(_back);
        toolbar.Children.Add(_toolbarTitle);

        _form = new Grid { Background = SettingsUi.FormBackground() };
        _form.RowDefinitions.Add(new RowDefinition { Height = new GridLength(ToolbarHeight) });
        _form.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _form.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _form.Children.Add(toolbar);
        Grid.SetRow(_pinned, 1);
        _form.Children.Add(_pinned);
        Grid.SetRow(_scroll, 2);
        _form.Children.Add(_scroll);
        // 侧栏和表单之间一条发丝线（mac 侧栏的右沿）
        var divider = _divider = new Border
        {
            Width = 1,
            HorizontalAlignment = HorizontalAlignment.Left,
            Background = Theme.Brush("Kitty.Hairline", Theme.Argb(20, 0, 0, 0)),
            IsHitTestVisible = false,
        };
        Grid.SetRowSpan(divider, 3);
        _form.Children.Add(divider);

        // ---- 侧栏
        var sidebar = new Grid();
        sidebar.RowDefinitions.Add(new RowDefinition { Height = new GridLength(ToolbarHeight) });
        sidebar.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        sidebar.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        var searchBox = new Grid { Margin = new Thickness(10, 0, 10, 8) };
        _search.Padding = new Thickness(30, 5, 8, 6);
        _search.CornerRadius = new CornerRadius(6);
        _search.MinHeight = 30;
        searchBox.Children.Add(_search);
        searchBox.Children.Add(new FontIcon
        {
            Glyph = Glyphs.Search,
            FontSize = 13,
            Foreground = Theme.TertiaryText(),
            HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(10, 0, 0, 0),
            IsHitTestVisible = false,
        });
        Grid.SetRow(searchBox, 1);
        sidebar.Children.Add(searchBox);
        _sidebarRows = new StackPanel { Spacing = 1, Padding = new Thickness(0, 0, 0, 12) };
        _sidebarRows.AddHandler(UIElement.KeyDownEvent, new KeyEventHandler(OnSidebarKeyDown), handledEventsToo: false);
        var sidebarScroll = new ScrollViewer
        {
            Content = _sidebarRows,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        };
        Grid.SetRow(sidebarScroll, 2);
        sidebar.Children.Add(sidebarScroll);
        // 「没有匹配的设置」在侧栏列表那一块的正中（mac List 的 overlay）
        _noMatch = new TextBlock
        {
            Text = T("没有匹配的设置"),
            FontSize = 13,
            Foreground = Theme.SecondaryText(),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
            Visibility = Visibility.Collapsed,
        };
        Grid.SetRow(_noMatch, 2);
        sidebar.Children.Add(_noMatch);

        // ---- 「高级…」那一层
        _sheetLayer = new Grid
        {
            Visibility = Visibility.Collapsed,
            Background = new SolidColorBrush(Theme.Argb(26, 0, 0, 0)),
        };
        Grid.SetColumnSpan(_sheetLayer, 2);

        // ---- 拖动条：顶上 48 整条（工具栏的 ‹ 另外挖出来，UpdateTitleBarPassthrough）
        var drag = new Border { Height = ToolbarHeight, VerticalAlignment = VerticalAlignment.Top, Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent) };
        Grid.SetColumnSpan(drag, 2);

        var shell = new Grid { RequestedTheme = Theme.ElementTheme, Background = PageBackground() };
        shell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(SidebarWidth) });
        shell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        shell.Children.Add(drag);
        shell.Children.Add(sidebar);
        Grid.SetColumn(_form, 1);
        shell.Children.Add(_form);
        shell.Children.Add(_sheetLayer);
        _dragStrip = drag;
        return shell;
    }

    private Border _dragStrip = null!;

    private Border _divider = null!;

    /// <summary>
    /// 换了外观（深浅色）：右边一栏的底、发丝线、侧栏每一行（色块的家族色分深浅两档）重新取色。设置里用的画刷是按当时的深浅色取的定色，
    /// 不会自己跟着变（Theme.Brush 的说明）。
    /// </summary>
    private void RepaintShell()
    {
        _form.Background = SettingsUi.FormBackground();
        _divider.Background = Theme.Brush("Kitty.Hairline", Theme.Argb(20, 0, 0, 0));
        foreach (var (tag, _, glyph) in Pages)
        {
            _pageItems[tag] = MakeSidebarRow(tag, glyph);
        }

        RebuildSidebar(force: true);
    }

    /// <summary>
    /// 内容通到标题栏（mac 的侧栏通到窗口顶）：顶上那一条能拖动窗口，工具栏的 ‹ 挖出来能点
    /// （InputNonClientPointerSource 的 Passthrough，按物理像素）。系统的三个钮照旧在右上角、48 高。
    /// </summary>
    private void ExtendIntoTitleBar()
    {
        ExtendsContentIntoTitleBar = true;
        try
        {
            AppWindow.TitleBar.PreferredHeightOption = Microsoft.UI.Windowing.TitleBarHeightOption.Tall;
        }
        catch (Exception ex)
        {
            Log.Warn($"settings.titlebar-height {ex.GetType().Name}");
        }

        SetTitleBar(_dragStrip);
        _shell.SizeChanged += (_, _) => UpdateTitleBarPassthrough();
    }

    private void UpdateTitleBarPassthrough()
    {
        if (_back.XamlRoot is not { } root || _back.ActualWidth <= 0)
        {
            return;
        }

        try
        {
            var scale = root.RasterizationScale;
            var bounds = _back.TransformToVisual(null).TransformBounds(new Windows.Foundation.Rect(0, 0, _back.ActualWidth, _back.ActualHeight));
            var rect = new Windows.Graphics.RectInt32(
                (int)Math.Round(bounds.X * scale), (int)Math.Round(bounds.Y * scale),
                (int)Math.Round(bounds.Width * scale), (int)Math.Round(bounds.Height * scale));
            InputNonClientPointerSource.GetForWindowId(AppWindow.Id).SetRegionRects(NonClientRegionKind.Passthrough, new[] { rect });
        }
        catch (Exception ex)
        {
            Log.Warn($"settings.titlebar-passthrough {ex.GetType().Name}");
        }
    }

    /// <summary>这一页左上角的 ‹ 点了回哪（mac 工具栏常驻的「‹」：各页上灰着，子页、详情页里能点；Alt + ← / 后退键另走 GoBack）。</summary>
    private void SetBack(string previousTitle, string automationName, Action click)
    {
        _backAction = click;
        _back.IsEnabled = true;
        AutomationProperties.SetName(_back, automationName);
        ToolTipService.SetToolTip(_back, T("返回{0}（Alt + ←）", previousTitle));
    }

    /// <summary>侧栏的一页（建一次，重排时挪来挪去）。</summary>
    private SidebarRow MakeSidebarRow(string tag, string glyph)
    {
        var title = PageTitle(tag);
        var tile = tag == "about" ? AppIconImage(20) : (FrameworkElement)KindTile.Create(FamilyForPage(tag), glyph, 20);
        tile.VerticalAlignment = VerticalAlignment.Center;
        var label = new TextBlock
        {
            Text = title,
            FontSize = 14,
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1,
        };
        // 行尾的「新」（mac 侧栏行的 badge：强调色的字，选中那一行上换成强调色上的字）
        var dot = new TextBlock
        {
            Text = WhatsNew.Label,
            FontSize = 12,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = new SolidColorBrush(Theme.AccentTextColor),
            VerticalAlignment = VerticalAlignment.Center,
            Visibility = Visibility.Collapsed,
        };
        var line = new Grid { ColumnSpacing = 8 };
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        line.Children.Add(tile);
        Grid.SetColumn(label, 1);
        line.Children.Add(label);
        Grid.SetColumn(dot, 2);
        line.Children.Add(dot);
        // 选中块（mac：左右各内缩 10、整行高、圆角 5）
        var highlight = new Border { CornerRadius = new CornerRadius(5), Padding = new Thickness(8, 0, 8, 0), Child = line, Height = 28 };
        var button = new Button
        {
            Content = highlight,
            Padding = new Thickness(0),
            Margin = new Thickness(10, 0, 10, 0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(5),
            Tag = tag,
        };
        SettingsUi.Plain(button);
        var row = new SidebarRow(button, highlight, tile, label, dot, title);
        button.Click += (_, _) => SelectPage(tag);
        button.PointerEntered += (_, _) => PaintRow(row, hovered: true);
        button.PointerExited += (_, _) => PaintRow(row, hovered: false);
        return row;
    }

    /// <summary>侧栏里此刻选中的那一页（插件的页从「插件」推进去：选中停在「插件」上）。</summary>
    private string SelectedSidebarPage => SettingsSidebar.PluginPages.Contains(_currentPage) ? "plugins" : _currentPage;

    /// <summary>一行的底和字：选中 + 窗口在前台 = 强调色填充 + 强调色上的字；选中 + 在后台 = 中性浅灰；指着 = 更淡的一层。</summary>
    private void PaintRow(SidebarRow row, bool hovered = false)
    {
        var selected = string.Equals(row.Button.Tag as string, SelectedSidebarPage, StringComparison.Ordinal);
        var emphasized = selected && _active;
        row.Highlight.Background = emphasized
            ? new SolidColorBrush(Theme.AccentColor)
            : selected
                ? Theme.Brush("Kitty.Fill.Selected", Theme.Argb(18, 0, 0, 0))
                : hovered ? Theme.Brush("Kitty.Fill.Hover", Theme.Argb(10, 0, 0, 0)) : new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        row.Label.Foreground = emphasized ? new SolidColorBrush(Theme.OnAccentColor) : Theme.PrimaryText();
        if (row.Dot is TextBlock badge)
        {
            badge.Foreground = new SolidColorBrush(emphasized ? Theme.OnAccentColor : Theme.AccentTextColor);
        }
        AutomationProperties.SetItemStatus(row.Button, selected ? T("已选中") : string.Empty);
    }

    /// <summary>点了侧栏的一页（同 mac 侧栏的选中）：从子页、详情回到那一页的列表。</summary>
    private void SelectPage(string tag)
    {
        if (_recordingAction is not null && tag != _currentPage)
        {
            return;
        }

        _serviceDetail = null;
        _launcherSubpage = null;
        _featuresPage = false;
        FlushDetail();
        _detail = null;
        BuildPage(tag);
    }

    /// <summary>
    /// 侧栏按此刻的样子重排（PLAN-v16 G2 / G3，同 mac SettingsRoot）：分组（中间两组带小标题、点标题收起 / 展开，收起了哪几组记在这台电脑），
    /// 搜索时全展开、当前页所在的组自己展开；关着的功能挪进最底下默认收起的「已关闭（N）」，色块变淡、读屏「X，已关闭」；
    /// 新功能那一行行尾一个小圆点，收起的组标题后也一个。没变化就只刷新选中。
    /// </summary>
    private void RebuildSidebar(bool force = false)
    {
        var settings = SettingsService.Current;
        var query = _sidebarQuery;
        var matches = SettingsSearch.Matching(SearchPages(), query, AbsentPlugins());
        var off = Pages.Select(page => page.Tag).Where(tag => Features.ForPage(tag) is { } feature && !Features.IsOn(feature)).ToHashSet();
        var collapsed = (settings.SettingsCollapsedGroups ?? new List<string>()).ToHashSet();
        // PLAN-v28 D2：插件在侧栏只有「插件」一行；搜到哪个插件（添加没添加都算）也让这一行出来
        if (query.Length > 0 && !matches.Contains("plugins") &&
            SearchPages().Any(page => SettingsSidebar.PluginPages.Contains(page.Tag) && SettingsSearch.Matches(page, query)))
        {
            matches.Add("plugins");
        }

        var groups = SettingsSidebar.Build(matches, off, Features.Plugins.Any() ? new[] { "plugins" } : Array.Empty<string>());
        var layout = groups.Select(group =>
        {
            var expanded = SettingsSidebar.IsExpanded(group, query.Length > 0, collapsed, settings.SettingsShowsOffFeatures, _currentPage);
            var marked = group.Pages.Where(page => WhatsNew.Marks(page, _whatsNewShown)).ToList();
            return (Group: group, Expanded: expanded, Marked: marked);
        }).ToList();
        var results = SearchResults(query);
        var signature = string.Join(",", results.Select(item => item.Id)) + "|" + string.Join("|", layout.Select(item =>
            $"{item.Group.Title}:{item.Expanded}:{string.Join(",", item.Group.Pages)}:{string.Join(",", item.Marked)}"));
        if (force || signature != _sidebarSignature)
        {
            _sidebarSignature = signature;
            _sidebarRows.Children.Clear();
            foreach (var result in ResultItems(results))
            {
                _sidebarRows.Children.Add(result);
            }

            var firstGroup = true;
            foreach (var (group, expanded, marked) in layout)
            {
                if (group.Title is not null || group.IsOff)
                {
                    _sidebarRows.Children.Add(GroupHeader(group, expanded, marked.Count > 0 && !expanded));
                }
                else if (!firstGroup)
                {
                    // 不写标题的组之间空一截（mac 侧栏的 Section 间距）
                    _sidebarRows.Children.Add(new Border { Height = 10 });
                }

                firstGroup = false;
                if (!expanded)
                {
                    continue;
                }

                foreach (var page in group.Pages)
                {
                    var row = _pageItems[page];
                    row.Tile.Opacity = group.IsOff ? SettingsUi.DisabledOpacity : 1;
                    row.Dot.Visibility = marked.Contains(page) ? Visibility.Visible : Visibility.Collapsed;
                    var spoken = group.IsOff ? T("{0}，已关闭", row.Title) : row.Title;
                    AutomationProperties.SetName(row.Button, marked.Contains(page) ? T("{0}，{1}", spoken, WhatsNew.Spoken) : spoken);
                    _sidebarRows.Children.Add(row.Button);
                }
            }

            _noMatch.Visibility = matches.Count == 0 && results.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        UpdateNavSelection();
    }

    /// <summary>组标题那一行（mac 侧栏 Section 的小标题，点了收起 / 展开）：小字标题（收起着、里面有新功能时后面一个小圆点）+ 右边的箭头。</summary>
    /// <remarks>组标题是 Core 给的中文（也是记「收起了哪几组」的键，Settings.SettingsCollapsedGroups），只在显示时翻（PLAN-v37）。</remarks>
    private Button GroupHeader(SidebarGroup group, bool expanded, bool dot)
    {
        var shown = group.IsOff ? T("已关闭（{0}）", group.Pages.Count) : T(group.Title ?? string.Empty);
        var grid = new Grid { ColumnSpacing = 6, Height = 24, Padding = new Thickness(8, 0, 8, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var title = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5 };
        title.Children.Add(new TextBlock
        {
            Text = shown,
            FontSize = 12,
            FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
            Foreground = Theme.TertiaryText(),
            VerticalAlignment = VerticalAlignment.Center,
        });
        if (dot)
        {
            title.Children.Add(NewMark.Dot());
        }

        grid.Children.Add(title);
        var chevron = new FontIcon
        {
            Glyph = expanded ? Glyphs.ChevronDown : Glyphs.ChevronRight,
            FontSize = 9,
            Foreground = Theme.TertiaryText(),
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(chevron, 2);
        grid.Children.Add(chevron);
        // 箭头只在指针停上去时出现（mac 系统侧栏 Section 的展开箭头）；键盘焦点落上去时也出现
        chevron.Opacity = 0;
        var button = new Button
        {
            Content = grid,
            Padding = new Thickness(0),
            Margin = new Thickness(10, 10, 10, 0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(5),
        };
        SettingsUi.Plain(button, Theme.Brush("Kitty.Fill.Hover", Theme.Argb(10, 0, 0, 0)));
        button.PointerEntered += (_, _) => chevron.Opacity = 1;
        button.PointerExited += (_, _) => chevron.Opacity = 0;
        button.GotFocus += (_, _) => chevron.Opacity = 1;
        button.LostFocus += (_, _) => chevron.Opacity = 0;
        AutomationProperties.SetName(button, T("{0}，{1}", shown, expanded ? T("已展开") : T("已折叠")));
        var name = group.IsOff ? "off" : group.Title ?? string.Empty;
        button.Click += (_, _) =>
        {
            var settings = SettingsService.Current;
            if (name == "off")
            {
                settings.SettingsShowsOffFeatures = !settings.SettingsShowsOffFeatures;
            }
            else
            {
                var collapsed = settings.SettingsCollapsedGroups ??= new List<string>();
                if (!collapsed.Remove(name))
                {
                    collapsed.Add(name);
                }
            }

            SaveOwn();
            RebuildSidebar();
        };
        return button;
    }

    /// <summary>侧栏里此刻选中的那一行跟上当前页；窗口标题、工具栏的页名跟着页（同 mac：窗口标题是页名）。</summary>
    private void UpdateNavSelection()
    {
        foreach (var row in _pageItems.Values)
        {
            PaintRow(row);
        }

        var title = _titleOverride ?? PageTitle(_currentPage);
        _toolbarTitle.Text = title;
        Title = title;
    }

    /// <summary>侧栏里 ↑↓ 在页之间走（同 mac 侧栏 List 的选中：换了就是那一页），焦点跟到那一行上。</summary>
    private void OnSidebarKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key is not (VirtualKey.Up or VirtualKey.Down))
        {
            return;
        }

        var rows = _sidebarRows.Children.OfType<Button>().Where(button => button.Tag is string).ToList();
        var index = rows.FindIndex(button => string.Equals(button.Tag as string, SelectedSidebarPage, StringComparison.Ordinal));
        var next = index < 0 ? 0 : index + (e.Key == VirtualKey.Down ? 1 : -1);
        if (next < 0 || next >= rows.Count)
        {
            return;
        }

        e.Handled = true;
        SelectPage((string)rows[next].Tag);
        rows[next].Focus(FocusState.Keyboard);
    }

    // ---- 「高级…」表单（mac AdvancedSheet）

    /// <summary>页面最后（按键行之后）右边一颗「高级…」（mac AdvancedButton）：表单里有新功能时左边挂「新」。功能关着也点得开（里面变灰，管数据的照常）。</summary>
    private void AddAdvancedRow(string page)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 4, 0, 0) };
        if (PlaceIsNew(page, SettingsIndex.Advanced))
        {
            // 强调色描边的「新」小胶囊（mac AdvancedButton 用 NewTag，不是圆点）
            var tag = SettingsUi.NewTag();
            tag.VerticalAlignment = VerticalAlignment.Center;
            row.Children.Add(tag);
        }

        var button = new Button { Content = T("高级…") };
        AutomationProperties.SetName(button, T("高级设置"));
        button.Click += (_, _) => OpenSubpage(page, SettingsIndex.Advanced);
        row.Children.Add(button);
        _content.Children.Add(Ungated(row));
    }

    /// <summary>
    /// 把这一页的「高级」建进表单、盖上去（BuildPage 里页面本身建好之后调）：建行时 _content 暂时换成表单里那一栏，
    /// 各页的 Build…Advanced 照旧往 _content 里加；变灰、连成一块也在那一栏里做。
    /// </summary>
    private void ShowAdvancedSheet(string page, Action build)
    {
        var body = new StackPanel { Spacing = 8, Margin = new Thickness(0, 0, 8, 0) };
        var pageContent = _content;
        _content = body;
        _buildingSheet = true;
        try
        {
            build();
            ApplyGate();
            SettingsUi.GroupCards(body, body.Spacing);
        }
        finally
        {
            _buildingSheet = false;
            _content = pageContent;
        }

        var title = T("{0} · 高级", PageTitle(page));
        var header = SettingsUi.Header(title, string.Empty, Pages.FirstOrDefault(entry => entry.Tag == page).Glyph, FamilyForPage(page));
        ((FrameworkElement)header).Margin = new Thickness(20, 18, 20, 10);
        var scroll = new ScrollViewer
        {
            Content = body,
            Padding = new Thickness(20, 12, 12, 16),
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            BorderBrush = Theme.Brush("Kitty.Hairline", Theme.Argb(20, 0, 0, 0)),
            BorderThickness = new Thickness(0, 1, 0, 1),
        };
        var done = new Button { Content = T("完成"), Style = Theme.Style("AccentButtonStyle"), MinWidth = 72 };
        done.Click += (_, _) => OpenSubpage(page, null);
        var bar = new Grid { Height = 52, Padding = new Thickness(20, 0, 20, 0) };
        if (ResetButton(page, SettingsIndex.Advanced) is { } reset)
        {
            reset.HorizontalAlignment = HorizontalAlignment.Left;
            reset.VerticalAlignment = VerticalAlignment.Center;
            reset.Margin = new Thickness(0);
            bar.Children.Add(reset);
        }

        done.HorizontalAlignment = HorizontalAlignment.Right;
        done.VerticalAlignment = VerticalAlignment.Center;
        bar.Children.Add(done);

        var layout = new Grid();
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        layout.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        layout.Children.Add(header);
        Grid.SetRow(scroll, 1);
        layout.Children.Add(scroll);
        Grid.SetRow(bar, 2);
        layout.Children.Add(bar);
        // mac sheet：宽 480、高 480，窗口矮时跟着矮（页面高 − 60）；从工具栏底下垂下来，圆角 10、投一片影子
        var card = new Border
        {
            Width = 480,
            Height = Math.Max(300, Math.Min(480, _shell.ActualHeight - ToolbarHeight - 12)),
            Margin = new Thickness(0, ToolbarHeight, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Top,
            CornerRadius = new CornerRadius(10),
            Background = SettingsUi.FormBackground(),
            BorderBrush = Theme.Brush("Kitty.Hairline", Theme.Argb(20, 0, 0, 0)),
            BorderThickness = new Thickness(1),
            Child = layout,
            Shadow = new ThemeShadow(),
            Translation = new Vector3(0, 0, 32),
            TabFocusNavigation = KeyboardNavigationMode.Cycle,
        };
        AutomationProperties.SetName(card, title);
        card.KeyDown += (_, args) =>
        {
            // Esc 关；↩ 是「完成」（mac .defaultAction）——焦点在输入框里、下拉开着时 Enter 留给它们
            var typing = args.OriginalSource is TextBox or PasswordBox or ComboBox { IsDropDownOpen: true };
            if (args.Key == VirtualKey.Escape || args.Key == VirtualKey.Enter && !typing)
            {
                args.Handled = true;
                OpenSubpage(page, null);
            }
        };
        _sheetLayer.Children.Clear();
        _sheetLayer.Children.Add(card);
        _sheetLayer.Visibility = Visibility.Visible;
        Motion.Entrance(card, MotionCurve.Settle, rise: -12);
        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            if (card.XamlRoot is not null && !FocusFirst(body))
            {
                done.Focus(FocusState.Programmatic);
            }
        });
    }

    /// <summary>表单里第一个能拿焦点的控件拿焦点（找不到返回 false）。</summary>
    private static bool FocusFirst(DependencyObject root)
        => FocusManager.FindFirstFocusableElement(root) is Control control && control.Focus(FocusState.Programmatic);

    private void HideAdvancedSheet()
    {
        _sheetLayer.Children.Clear();
        _sheetLayer.Visibility = Visibility.Collapsed;
    }
}
