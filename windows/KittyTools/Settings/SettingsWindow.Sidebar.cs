// 设置窗的外壳（PLAN-v44，2026-12-11 推翻 PLAN-v7 U6：照 mac 的 Settings/SettingsWindow.swift）：
// - 左边一整条侧栏（内容通到标题栏，顶上 48 留给拖动），搜索框在上，下面一行一页：20 的家族色块 + 页名；分组（中间两组带小标题、点了收起），
//   关着的功能挪进最底下默认收起的「已关闭（N）」，插件只有一行「插件」。选中块自己画：窗口在前台时强调色填充 + 强调色上的字，
//   不在前台时退成中性的浅灰（同 mac，在后台不喊人）；点下去选中块当场挪、右边的页下一拍才换（SettingsWindow.Pages.cs）。↑↓ 在页之间走（同 mac List 的选中）。
// - 右边一栏：顶上 48 的工具栏（页名；有上一级时左边一个 ‹，根页不放、页名和下面正文同一条左边线，PLAN-v53；系统的三个钮在右上角），
//   下面页头（一句说明 + 总开关，钉住；没有就不画），再下面分组表单（滚）。
// - 「高级…」是盖在窗口上的表单（mac 的 sheet：宽 480、高 480，窗口矮时跟着矮；页头 + 表单 + 底栏左「恢复默认」右「完成」，Esc 关）。
//   表单（还有欢迎引导）挂在工具栏下沿、从工具栏底下滑出来 / 收回去（合成器裁在工具栏以下），背后不变暗、只挡住点击和焦点（PLAN-v44 复查）。
// - 侧栏右沿 4 宽的拖条能拖宽窄（mac 170–240，字大一号 +10：180–250）。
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
    /// <summary>侧栏宽（mac navigationSplitViewColumnWidth ideal 190，Windows 的字大一号多给 10）；能拖的范围同样 +10（mac 170–240）。</summary>
    private const double SidebarWidth = 200;

    private const double SidebarMinWidth = 180;

    private const double SidebarMaxWidth = 250;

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

    /// <summary>‹ 点了做什么（这一页 SetBack 给的；null = 没有上一级，不显示 ‹）。</summary>
    private Action? _backAction;

    /// <summary>工具栏里 ‹ 和页名那一排。</summary>
    private StackPanel _toolbar = null!;

    /// <summary>表单那一层（盖在整扇窗口上，挡住点击；不变暗）。</summary>
    private Grid _sheetLayer = null!;

    /// <summary>表单挂的地方：工具栏下面那一块，裁掉上沿（表单从工具栏底下滑出来）。「高级…」和欢迎引导都放这里，后放的在上面。</summary>
    private Grid _sheetHost = null!;

    /// <summary>正在收回去的表单（不再挡点击、不算开着）。</summary>
    private readonly HashSet<Border> _closingSheets = new();

    /// <summary>开着的「高级…」表单：哪一页、卡、里面那一栏的滚动（同一页重建时接着用，B2）。</summary>
    private sealed record AdvancedSheet(string Page, Border Card, ScrollViewer Scroll);

    private AdvancedSheet? _advanced;

    /// <summary>侧栏那一列（拖条改它的宽）。</summary>
    private ColumnDefinition _sidebarColumn = null!;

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
            Visibility = Visibility.Collapsed,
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
        _toolbar = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
        _toolbar.Children.Add(_back);
        _toolbar.Children.Add(_toolbarTitle);

        _form = new Grid { Background = SettingsUi.FormBackground() };
        _form.RowDefinitions.Add(new RowDefinition { Height = new GridLength(ToolbarHeight) });
        _form.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        _form.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _form.Children.Add(_toolbar);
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
        // 指上去、拿焦点时底色不变、不描边（mac 侧栏的搜索框是一块浅灰的圆角）：Kitty.InputStyle 之外再把模板里这几种状态的底和线换掉
        var inputFill = Theme.Brush("Kitty.Input", Theme.Argb(11, 0, 0, 0));
        var noLine = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        foreach (var key in new[] { "TextControlBackground", "TextControlBackgroundPointerOver", "TextControlBackgroundFocused" })
        {
            _search.Resources[key] = inputFill;
        }

        foreach (var key in new[] { "TextControlBorderBrush", "TextControlBorderBrushPointerOver", "TextControlBorderBrushFocused", "TextControlElevationBorderFocusedBrush" })
        {
            _search.Resources[key] = noLine;
        }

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
        // 侧栏只占一个 Tab 停点（同 mac 的 List）：拿到焦点的那一行是停点，换行靠 ↑↓（PLAN-v44 复查 B3）
        _sidebarRows.GotFocus += (_, args) => UpdateSidebarTabStops(args.OriginalSource as Button);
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

        // ---- 表单那一层（mac 的 sheet 背后不变暗：透明的底只挡点击，开着表单时才有底，PLAN-v44 复查外壳 3）
        _sheetHost = new Grid { Margin = new Thickness(0, ToolbarHeight, 0, 0) };
        _sheetHost.SizeChanged += (_, args) =>
        {
            // 表单从工具栏底下滑出来：工具栏那一截裁掉（Grid 不裁子元素，合成层按大小裁）
            try
            {
                var visual = Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementVisual(_sheetHost);
                var area = visual.Compositor.CreateRectangleGeometry();
                area.Size = new Vector2((float)args.NewSize.Width, (float)args.NewSize.Height);
                visual.Clip = visual.Compositor.CreateGeometricClip(area);
            }
            catch (Exception ex)
            {
                Log.Warn($"settings.sheet-clip {ex.GetType().Name}");
            }

            // 「高级…」的高跟着页面高（mac max(300, min(480, 页面高 − 60))，PLAN-v44 复查外壳 10）
            if (_advanced is { } open)
            {
                open.Card.Height = AdvancedSheetHeight();
            }

            if (_onboardingCard is { } intro)
            {
                FitOnboarding(intro);
            }
        };
        _sheetLayer = new Grid { Visibility = Visibility.Collapsed, Children = { _sheetHost } };
        Grid.SetColumnSpan(_sheetLayer, 2);

        // ---- 拖动条：顶上 48 整条（工具栏的 ‹ 另外挖出来，UpdateTitleBarPassthrough）
        var drag = new Border { Height = ToolbarHeight, VerticalAlignment = VerticalAlignment.Top, Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent) };
        Grid.SetColumnSpan(drag, 2);

        var shell = new Grid { RequestedTheme = Theme.ElementTheme, Background = PageBackground() };
        // 开关、下拉框、输入框照 mac 的小号控件（.controlSize(.small)）：合并 WinUI 自带的紧凑密度（PLAN-v44 复查外壳 4）。
        // 开关的大小是模板写死的 40 × 20、紧凑密度不改它，留着（MAC-DIFF：再缩点按目标就不到 Windows 的下限）
        try
        {
            shell.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri("ms-appx:///Microsoft.UI.Xaml/DensityStyles/Compact.xaml") });
        }
        catch (Exception ex)
        {
            Log.Warn($"settings.compact-density {ex.GetType().Name}");
        }

        _sidebarColumn = new ColumnDefinition { Width = new GridLength(SidebarWidth) };
        shell.ColumnDefinitions.Add(_sidebarColumn);
        shell.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        shell.Children.Add(drag);
        shell.Children.Add(sidebar);
        Grid.SetColumn(_form, 1);
        shell.Children.Add(_form);
        var splitter = SidebarSplitter();
        shell.Children.Add(splitter);
        shell.Children.Add(_sheetLayer);
        _dragStrip = drag;
        // 表单开着时焦点出不了表单（真模态，PLAN-v44 复查 B7）：Tab、F6、读屏跳过去的焦点都拦回来；表单里弹出的菜单、浮层不在这棵树里，不受影响
        shell.GettingFocus += (_, args) =>
        {
            if (TopSheet() is { } top && args.NewFocusedElement is { } target && !IsInside(target, top))
            {
                args.TryCancel();
            }
        };
        // 点在表单的空白处：焦点会变成「没有」，之后 Esc、↩ 没有人接。留在原来那一项上
        shell.LosingFocus += (_, args) =>
        {
            if (args.NewFocusedElement is null && TopSheet() is not null)
            {
                args.TryCancel();
            }
        };
        return shell;
    }

    /// <summary>
    /// 侧栏右沿的拖条（mac 侧栏能拖宽窄，PLAN-v44 复查外壳 9）：4 宽、指上去是左右箭头，拖的时候改侧栏那一列的宽（180–250）。
    /// ponytail: 宽度不记（重开回 200）；要记就加一个这台电脑自己的偏好键（不同步）。
    /// </summary>
    private FrameworkElement SidebarSplitter()
    {
        var splitter = new ResizeStrip
        {
            Width = 4,
            Margin = new Thickness(0, ToolbarHeight, -2, 0),
            HorizontalAlignment = HorizontalAlignment.Right,
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
        };
        AutomationProperties.SetAccessibilityView(splitter, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        var start = 0.0;
        var startWidth = SidebarWidth;
        var dragging = false;
        splitter.PointerPressed += (_, args) =>
        {
            if (!args.GetCurrentPoint(splitter).Properties.IsLeftButtonPressed)
            {
                return;
            }

            dragging = splitter.CapturePointer(args.Pointer);
            start = args.GetCurrentPoint(_shell).Position.X;
            startWidth = _sidebarColumn.ActualWidth;
            args.Handled = true;
        };
        splitter.PointerMoved += (_, args) =>
        {
            if (!dragging)
            {
                return;
            }

            var width = Math.Clamp(startWidth + args.GetCurrentPoint(_shell).Position.X - start, SidebarMinWidth, SidebarMaxWidth);
            _sidebarColumn.Width = new GridLength(Math.Round(width));
            args.Handled = true;
        };
        void Release()
        {
            if (!dragging)
            {
                return;
            }

            dragging = false;
            // ‹ 跟着右边一栏挪了：工具栏上能点的那一块重算
            DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, UpdateTitleBarPassthrough);
        }

        splitter.PointerReleased += (_, args) =>
        {
            splitter.ReleasePointerCapture(args.Pointer);
            Release();
        };
        splitter.PointerCaptureLost += (_, _) => Release();
        Grid.SetColumn(splitter, 0);
        return splitter;
    }

    /// <summary>侧栏拖条：指上去是左右箭头（ProtectedCursor 只有子类设得了）。</summary>
    private sealed partial class ResizeStrip : Grid
    {
        public ResizeStrip() => ProtectedCursor = InputSystemCursor.Create(InputSystemCursorShape.SizeWestEast);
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
        // 拖到缩放不同的屏上、逻辑尺寸没变时 SizeChanged 不来：按物理像素算的那一块要跟着重算（PLAN-v44 复查 B5）
        var watchingRoot = false;
        _shell.Loaded += (_, _) =>
        {
            if (!watchingRoot && _shell.XamlRoot is { } root)
            {
                watchingRoot = true;
                root.Changed += (_, _) => UpdateTitleBarPassthrough();
            }
        };
    }

    private void UpdateTitleBarPassthrough()
    {
        // 根页没有 ‹：清掉原来挖出来的那一块，不然标题栏那一截仍然拖不动窗口
        if (_back.Visibility != Visibility.Visible)
        {
            try
            {
                InputNonClientPointerSource.GetForWindowId(AppWindow.Id).ClearRegionRects(NonClientRegionKind.Passthrough);
            }
            catch (Exception ex)
            {
                Log.Warn($"settings.titlebar-passthrough {ex.GetType().Name}");
            }

            return;
        }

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

    /// <summary>这一页左上角的 ‹ 点了回哪（子页、详情页、插件的页才有；Alt + ← / 后退键另走 GoBack）。</summary>
    private void SetBack(string previousTitle, string automationName, Action click)
    {
        _backAction = click;
        AutomationProperties.SetName(_back, automationName);
        ToolTipService.SetToolTip(_back, T("返回{0}（Alt + ←）", previousTitle));
    }

    /// <summary>
    /// 页建好之后摆工具栏左边（mac SettingsBackButton，PLAN-v53）：有上一级时「‹」占左边、页名跟在后面；根页什么都不放，
    /// 页名的左边和下面正文的左边（20）对齐。工具栏一直是 48 高，换来换去下面不跳。
    /// </summary>
    private void UpdateBack()
    {
        var shown = _backAction is not null;
        _toolbar.Margin = new Thickness(shown ? 12 : 20, 0, 0, 0);
        if (_back.Visibility == Visibility.Visible != shown)
        {
            _back.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
            // 排好版才量得到它在哪
            DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, UpdateTitleBarPassthrough);
        }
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
        return row;
    }

    /// <summary>侧栏里此刻选中的那一页：点了还没换过去时是点的那一页（SettingsPick）；插件的页从「插件」推进去，选中停在「插件」上。</summary>
    private string SelectedSidebarPage => SettingsSidebar.SidebarPage(_pick.Shown);

    /// <summary>
    /// 一行的底和字：选中 + 窗口在前台 = 强调色填充 + 强调色上的字；选中 + 在后台 = 中性浅灰；指上去不铺底（同 mac 侧栏，PLAN-v44 复查外壳 2）。
    /// 高对比度时强调色用系统的高亮色 / 高亮字色（B4）。
    /// </summary>
    private void PaintRow(SidebarRow row)
    {
        var selected = string.Equals(row.Button.Tag as string, SelectedSidebarPage, StringComparison.Ordinal);
        var emphasized = selected && _active;
        row.Highlight.Background = emphasized
            ? AccentFill()
            : selected
                ? Theme.Brush("Kitty.Fill.Selected", Theme.Argb(18, 0, 0, 0))
                : new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        row.Label.Foreground = emphasized ? OnAccentInk() : Theme.PrimaryText();
        if (row.Dot is TextBlock badge)
        {
            badge.Foreground = emphasized ? OnAccentInk() : new SolidColorBrush(Theme.AccentTextColor);
        }
        AutomationProperties.SetItemStatus(row.Button, selected ? T("已选中") : string.Empty);
    }

    /// <summary>强调色的填充：平时是设置里选的强调色，高对比度时是系统的高亮色（Kitty.Accent 在高对比度字典里就是它）。</summary>
    internal static Brush AccentFill()
        => Theme.IsHighContrast ? Theme.Brush("Kitty.Accent", Theme.AccentColor) : new SolidColorBrush(Theme.AccentColor);

    /// <summary>强调色上的字：高对比度时是系统的高亮字色。</summary>
    internal static Brush OnAccentInk()
        => Theme.IsHighContrast ? Theme.Brush("Kitty.OnAccent", Theme.OnAccentColor) : new SolidColorBrush(Theme.OnAccentColor);

    /// <summary>
    /// 侧栏按此刻的样子重排（PLAN-v16 G2 / G3，同 mac SettingsRoot）：分组（中间两组带小标题、点标题收起 / 展开，收起了哪几组记在这台电脑），
    /// 搜索时全展开、当前页所在的组自己展开；关着的功能挪进最底下默认收起的「已关闭（N）」，色块变淡、读屏「X，已关闭」；
    /// 新功能那一行行尾一个小圆点，收起的组标题后也一个。没变化就只刷新选中。
    /// </summary>
    private void RebuildSidebar(bool force = false)
    {
        var settings = SettingsService.Current;
        var query = _sidebarQuery;
        // 列的页 = 页的词对上的 + 搜到的行所在的页（ListedPages，PLAN-v41 复查 A1，同 mac SettingsPage.listed）
        var matches = ListedPages(query);
        var off = Pages.Select(page => page.Tag).Where(tag => Features.ForPage(tag) is { } feature && !Features.IsOn(feature)).ToHashSet();
        var collapsed = (settings.SettingsCollapsedGroups ?? new List<string>()).ToHashSet();
        // PLAN-v28 D2：插件在侧栏只有「插件」一行；搜到哪个插件（添加没添加都算）都是这一行出来——没添加的 Matching 算成插件页对上，
        // 添加了的页（和搜到的行在添加了的插件页上）Build 算到「插件」那一行（SidebarPage）
        var groups = SettingsSidebar.Build(matches, off);
        var layout = groups.Select(group =>
        {
            var expanded = SettingsSidebar.IsExpanded(group, query.Length > 0, collapsed, settings.SettingsShowsOffFeatures, _currentPage);
            var marked = group.Pages.Where(page => page == "plugins" ? WhatsNew.MarksPlugins(_whatsNewShown) : WhatsNew.Marks(page, _whatsNewShown)).ToList();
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
        // 指上去不铺底（mac 侧栏的组标题只露出箭头，PLAN-v44 复查外壳 2）
        SettingsUi.Plain(button);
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

        UpdateTitle();
        UpdateSidebarTabStops(null);
    }

    /// <summary>工具栏的页名、窗口标题：推进去的子页、详情页写它自己的名字（详情页里改名时跟着改）。</summary>
    private void UpdateTitle()
    {
        var title = _titleOverride ?? PageTitle(_currentPage);
        if (_toolbarTitle.Text != title)
        {
            _toolbarTitle.Text = title;
            Title = title;
        }
    }

    /// <summary>
    /// 侧栏只留一个 Tab 停点（PLAN-v44 复查 B3，同 mac 的 List：Tab 进来落在选中的那一行，行间用 ↑↓）：焦点在侧栏里的那一项，
    /// 不在就是选中的那一页，它不在侧栏里（筛掉了、组收着）就是第一项。
    /// </summary>
    private void UpdateSidebarTabStops(Button? focused)
    {
        var items = _sidebarRows.Children.OfType<Button>().ToList();
        if (focused is null && _sidebarRows.XamlRoot is { } root)
        {
            focused = FocusManager.GetFocusedElement(root) as Button;
        }

        var home = focused is not null && items.Contains(focused)
            ? focused
            : items.FirstOrDefault(item => string.Equals(item.Tag as string, SelectedSidebarPage, StringComparison.Ordinal)) ?? items.FirstOrDefault();
        foreach (var item in items)
        {
            item.IsTabStop = ReferenceEquals(item, home);
        }
    }

    /// <summary>
    /// 侧栏里 ↑↓ 从焦点所在的那一项往上 / 往下走（PLAN-v44 复查 B6：「设置项」结果、组标题也在里面）；落到一页上就是选中那一页
    /// （同 mac 侧栏 List 的选中：换了就是那一页），焦点跟过去。
    /// </summary>
    private void OnSidebarKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key is not (VirtualKey.Up or VirtualKey.Down))
        {
            return;
        }

        var items = _sidebarRows.Children.OfType<Button>().ToList();
        var focused = _sidebarRows.XamlRoot is { } root ? FocusManager.GetFocusedElement(root) as Button : null;
        var index = focused is null ? -1 : items.IndexOf(focused);
        if (index < 0)
        {
            index = items.FindIndex(button => string.Equals(button.Tag as string, SelectedSidebarPage, StringComparison.Ordinal));
        }

        var next = index < 0 ? 0 : index + (e.Key == VirtualKey.Down ? 1 : -1);
        if (next < 0 || next >= items.Count)
        {
            return;
        }

        e.Handled = true;
        var target = items[next];
        if (target.Tag is string page)
        {
            SelectPage(page);
        }

        // 停点先挪过去再给焦点（IsTabStop = false 的拿不到焦点）
        UpdateSidebarTabStops(target);
        target.Focus(FocusState.Keyboard);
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
    /// previous：同一页重建前开着的那份（拨开关、恢复默认）——不重演入场、滚到原来的位置、焦点放回原来那一项（PLAN-v44 复查 B2）。
    /// </summary>
    private void ShowAdvancedSheet(string page, Action build, AdvancedSheet? previous)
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
        // mac sheet：宽 480、高 480，窗口矮时跟着矮（页面高 − 60）；挂在工具栏下沿，圆角 10、投一片影子
        var card = SheetCard(layout);
        card.Width = 480;
        card.Height = AdvancedSheetHeight();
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
        _advanced = new AdvancedSheet(page, card, scroll);
        // 欢迎引导开着时「高级…」垫在它下面
        // 设置窗在后台（截图自检）时不滑，同换页
        PresentSheet(card, animate: previous is null && _active && AppWindow.IsVisible, below: _onboardingCard);
        if (previous is null)
        {
            DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
            {
                if (card.XamlRoot is not null && TopSheet() == card && !FocusFirst(body))
                {
                    done.Focus(FocusState.Programmatic);
                }
            });
            return;
        }

        // 同一页重建：滚动和焦点接着原来的（焦点按「第几个控件」找回来，重建出来的结构一样）
        var offset = previous.Scroll.VerticalOffset;
        var focusAt = -1;
        if (previous.Card.XamlRoot is { } root && FocusManager.GetFocusedElement(root) is Control focused)
        {
            var before = new List<Control>();
            CollectControls(previous.Card, before);
            focusAt = before.IndexOf(focused);
        }

        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            if (card.XamlRoot is null)
            {
                return;
            }

            scroll.ChangeView(null, offset, null, disableAnimation: true);
            var after = new List<Control>();
            CollectControls(card, after);
            if (focusAt >= 0 && focusAt < after.Count && after[focusAt].Focus(FocusState.Programmatic))
            {
                return;
            }

            if (TopSheet() == card && !FocusFirst(body))
            {
                done.Focus(FocusState.Programmatic);
            }
        });
    }

    /// <summary>「高级…」多高：mac max(300, min(480, 页面高 − 60))，页面高 = 工具栏下面那一块。</summary>
    private double AdvancedSheetHeight() => Math.Max(300, Math.Min(480, (_sheetHost.ActualHeight > 0 ? _sheetHost.ActualHeight : 552) - 60));

    /// <summary>
    /// 表单的外框（mac sheet：表单底色、圆角 10、发丝线描边、一片影子；Tab 在里面转圈）。background 不给是表单底色。
    /// 分两层：外面这层只管摆和滑（合成器），影子和它的 z（XAML 的 Translation）在里面那层。放在同一个元素上，点击判定会把它离左边的
    /// 距离多算一遍——画面照常，点哪都没反应，像整个卡死（2026-12-28 用户报；--settings-probe 角色 s 守着）。
    /// </summary>
    private static Border SheetCard(UIElement child, Brush? background = null) => new()
    {
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Top,
        TabFocusNavigation = KeyboardNavigationMode.Cycle,
        Child = new Border
        {
            CornerRadius = new CornerRadius(10),
            Background = background ?? SettingsUi.FormBackground(),
            BorderBrush = Theme.Brush("Kitty.Hairline", Theme.Argb(20, 0, 0, 0)),
            BorderThickness = new Thickness(1),
            Child = child,
            Shadow = new ThemeShadow(),
            Translation = new Vector3(0, 0, 32),
        },
    };

    /// <summary>
    /// 盖上一张表单（mac sheet，PLAN-v44 复查外壳 11 / 15）：挂在工具栏下沿，从工具栏底下滑下来（settle；减弱动态效果时只淡入）。
    /// 表单那一层开始挡点击；below：垫在这一张下面（欢迎引导开着时再开「高级…」）。读屏把它当对话框（B7）。
    /// </summary>
    private void PresentSheet(Border card, bool animate, Border? below = null)
    {
        AutomationProperties.SetIsDialog(card, true);
        var under = below is not null ? _sheetHost.Children.IndexOf(below) : -1;
        if (under >= 0)
        {
            _sheetHost.Children.Insert(under, card);
        }
        else
        {
            _sheetHost.Children.Add(card);
        }

        UpdateSheetLayer();
        if (!animate)
        {
            return;
        }

        if (Motion.Reduced)
        {
            Motion.Appear(card);
            return;
        }

        Motion.SlideFrom(card, 0, -SheetTravel(card), MotionCurve.Settle);
    }

    /// <summary>收起一张表单：滑回工具栏底下再撤（减弱动态效果、不要动画时直接撤）；收的时候已经不挡点击、不算开着。</summary>
    private void DismissSheet(Border card, bool animate)
    {
        if (!_sheetHost.Children.Contains(card) || !_closingSheets.Add(card))
        {
            return;
        }

        card.IsHitTestVisible = false;
        UpdateSheetLayer();
        var spring = animate && card.XamlRoot is not null && _active && AppWindow.IsVisible ? MotionCurves.Effective(MotionCurve.Settle, Motion.Reduced) : null;
        if (spring is not { } curve)
        {
            Remove();
            return;
        }

        Motion.SlideTo(card, 0, -SheetTravel(card), MotionCurve.Settle);
        var timer = DispatcherQueue.CreateTimer();
        timer.IsRepeating = false;
        timer.Interval = curve.Period;
        timer.Tick += (_, _) => Remove();
        timer.Start();

        void Remove()
        {
            _closingSheets.Remove(card);
            _sheetHost.Children.Remove(card);
            UpdateSheetLayer();
        }
    }

    /// <summary>滑多远：整张藏到工具栏上面（再多一截，影子也藏住）。</summary>
    private double SheetTravel(Border card)
        => (double.IsNaN(card.Height) ? Math.Max(card.ActualHeight, _sheetHost.ActualHeight) : card.Height) + 24;

    /// <summary>开着的表单里最上面那一张（收回去的不算）；没有是 null。</summary>
    private Border? TopSheet()
        => _sheetHost.Children.OfType<Border>().LastOrDefault(card => !_closingSheets.Contains(card));

    /// <summary>有开着的表单时那一层挡住点击（透明的底，mac sheet 不变暗）；全收了就不挡、藏起来。</summary>
    private void UpdateSheetLayer()
    {
        _sheetLayer.Background = TopSheet() is not null ? new SolidColorBrush(Microsoft.UI.Colors.Transparent) : null;
        _sheetLayer.Visibility = _sheetHost.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>target 在不在 root 里（往上找父级）。</summary>
    private static bool IsInside(DependencyObject target, DependencyObject root)
    {
        for (var node = target; node is not null; node = VisualTreeHelper.GetParent(node))
        {
            if (ReferenceEquals(node, root))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>一块里的控件按建的先后排（同一份代码建两遍排出来一样：重建后按序号把焦点找回来）。</summary>
    private static void CollectControls(DependencyObject? node, List<Control> into)
    {
        switch (node)
        {
            case Control control:
                into.Add(control);
                if (control is ContentControl { Content: DependencyObject content })
                {
                    CollectControls(content, into);
                }
                else if (control is ItemsControl items)
                {
                    foreach (var item in items.Items.OfType<DependencyObject>())
                    {
                        CollectControls(item, into);
                    }
                }

                break;
            case Panel panel:
                foreach (var child in panel.Children)
                {
                    CollectControls(child, into);
                }

                break;
            case Border border:
                CollectControls(border.Child, into);
                break;
        }
    }

    /// <summary>表单里第一个能拿焦点的控件拿焦点（找不到返回 false）。</summary>
    private static bool FocusFirst(DependencyObject root)
        => FocusManager.FindFirstFocusableElement(root) is Control control && control.Focus(FocusState.Programmatic);
}
