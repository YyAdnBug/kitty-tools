// App 快捷键的面板（PLAN-v32；照 mac AppShortcuts/AppShortcutsView.swift，0.10.2 改版 ef706e0c / 82cd340f）：外壳同选状态的面板
// （亚克力、DWM 圆角阴影、置顶、不进 Alt+Tab），鼠标所在屏中央。顶上一行程序图标、名字、多少个快捷键，右边一个搜索框；下面不画卡片，
// 像菜单那样连续分栏（排版在 Core AppShortcutsLayout）：组名一行小字，组可以接到下一栏（栏顶写「续」），栏间一根发丝线；子菜单在组里起
// 一行小标题，下面几行缩进、带一根引导线。每行：标题（一行截断，末尾的「…」照菜单画回来），右边快捷键（修饰键「Ctrl+Shift+」次要色、
// 主键主色加粗，主键对成一列；两段式的两段）。灰着的不画灰（菜单的灰不灰要打开时程序才更新，读的时候不准，同 mac）。
// - 按着修饰键弹出时不拿键盘（WS_EX_NOACTIVATE + SW_SHOWNOACTIVATE，同复制即译的浮窗）：搜索框占位写「点这里搜索」；点一行执行，
//   点别处（多半是搜索框）= 留住：去掉不激活、拿到前台和键盘，焦点进搜索框。按住别的修饰键时只亮带它们的行（SetHeldModifiers）。
// - 留住时：打字就搜（标题、子菜单、菜单名，中文也认拼音全拼和首字母），搜到的字黄底；↑↓ 换选中、Enter 执行、Esc 先清空再收起；
//   按列表里有的 Ctrl / Alt 组合 = 执行那一项，编辑搜索框的照常给搜索框（Ctrl+W 收起），别的只收起；失去激活就收起。面板大小不跟着搜索变。
// - 整块一起出来（同 mac OverlayPanel：整扇连底板原地淡入，顶上那一行也跟着；用户关掉的整扇淡出，执行一行收的当场没，PanelStandIn），各栏不依次浮现（PLAN-v45 R247，mac 52c83d2e：
//   2026-12-09 用户拍板去掉 F1 的逐栏浮现——上百行时挤着淡入、机器忙时面板停在半透明；同类和系统菜单也都是整块出现。
//   以后也别给这块面板加逐栏 / 逐行的入场动画）。
// - 尺寸照 mac AppShortcutsLayout（行 22、顶上 46、主键格 18、空的 380 × 210、最窄 440，PLAN-v45 对齐）；栏最宽 320（mac 300）见 Core 那一行。
// - 读不到、一条都没有、没读完、搜不到各有一句话（mac E1）。
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI.Text;
using Microsoft.UI.Windowing;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Documents;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Windows.Graphics;
using Windows.Storage.Streams;
using Windows.System;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;
using Color = Windows.UI.Color;

namespace KittyTools;

internal sealed partial class AppShortcutsWindow : Window
{
    private readonly Action<MenuShortcut> _perform;
    private readonly Action _unwatch;
    private readonly Grid _root;
    private readonly Image _icon;
    private readonly TextBlock _name;
    private readonly TextBlock _count;
    private readonly TextBlock _unfinished;
    private readonly Border _searchBox;
    private readonly TextBox _search;
    private readonly Grid _body;
    private readonly ScrollViewer _scroll;
    private readonly StackPanel _columns;
    private readonly TextBlock _measure = new() { FontSize = 13 };
    private readonly HWND _hwnd;

    /// <summary>看得见的各行（id → 那一行和它的菜单项）：换选中、按修饰键筛的时候改它们的底色和透明度。</summary>
    private readonly Dictionary<string, (Border Row, MenuShortcut Item)> _rows = new(StringComparer.Ordinal);

    /// <summary>每一行搜索用的字：第一次搜时才算。</summary>
    private readonly Dictionary<string, MenuSearchKey> _keys = new(StringComparer.Ordinal);

    private MenuReading _reading = MenuReading.Empty;
    private List<MenuGroup> _groups = new();
    private List<MenuGroup> _found = new();
    private ShortcutsLayout _layout = AppShortcutsLayout.Make(Array.Empty<IReadOnlyList<MenuLine>>(), AppShortcutsLayout.MinColumnWidth, 1440, 900);
    private ShortcutsLayout _opened = AppShortcutsLayout.Make(Array.Empty<IReadOnlyList<MenuLine>>(), AppShortcutsLayout.MinColumnWidth, 1440, 900);
    private string _query = string.Empty;
    private string? _selection;
    private string _holdName = "Ctrl";
    private IReadOnlySet<string> _held = new HashSet<string>();
    private IntPtr _target;
    private bool _shown;
    private bool _staying;
    private bool _hiding;
    /// <summary>正隐身着等第一帧（WindowReveal 还没显形）：这时关掉没有样子可照。</summary>
    private bool _revealing;
    private bool _openedByKey;
    private bool _quietSearch;
    private bool _rowPressed;
    private bool _prepared;

    public AppShortcutsWindow(Action<MenuShortcut> perform, Action unwatch)
    {
        _perform = perform;
        _unwatch = unwatch;
        Title = T("{0} App 快捷键", Paths.ProductName);

        _icon = new Image { Width = 28, Height = 28, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetAccessibilityView(_icon, AccessibilityView.Raw);
        _name = new TextBlock
        {
            FontSize = 17,
            FontWeight = FontWeights.SemiBold,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _count = new TextBlock { FontSize = 13, Foreground = Theme.SecondaryText(), VerticalAlignment = VerticalAlignment.Center };
        _unfinished = new TextBlock
        {
            Text = T("没读完：这个程序没响应"),
            FontSize = 12,
            Foreground = Theme.Brush("Kitty.WarningStroke", Theme.Value(0xC2410C, 0xFB923C)),
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            Visibility = Visibility.Collapsed,
        };
        _search = new TextBox
        {
            FontSize = 13,
            MinWidth = 120,
            BorderThickness = new Thickness(0),
            Background = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0)),
            VerticalAlignment = VerticalAlignment.Center,
            Padding = new Thickness(4, 4, 4, 4),
        };
        SearchLine.MakePlain(_search);
        AutomationProperties.SetName(_search, T("搜索快捷键"));
        _search.TextChanged += (_, _) =>
        {
            if (!_quietSearch)
            {
                ApplySearch(_search.Text);
            }
        };
        var searchRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        searchRow.Children.Add(new FontIcon { Glyph = Glyphs.Search, FontSize = 12, Foreground = Theme.TertiaryText(), VerticalAlignment = VerticalAlignment.Center });
        searchRow.Children.Add(_search);
        _searchBox = new Border
        {
            Child = searchRow,
            Height = 28,
            MinWidth = 120,
            MaxWidth = 240,
            Padding = new Thickness(8, 0, 4, 0),
            CornerRadius = Theme.Corner("Kitty.Corner.Control"),
            Background = Theme.Brush("Kitty.Input", Theme.Argb(15, 0, 0, 0)),
            VerticalAlignment = VerticalAlignment.Center,
        };

        var header = new Grid { Height = 32, ColumnSpacing = 10, VerticalAlignment = VerticalAlignment.Top };
        foreach (var width in new[] { GridLength.Auto, GridLength.Auto, GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto })
        {
            header.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
        }

        AddAt(header, _icon, 0);
        AddAt(header, _name, 1);
        AddAt(header, _count, 2);
        AddAt(header, _unfinished, 4);
        AddAt(header, _searchBox, 5);

        _columns = new StackPanel { Orientation = Orientation.Horizontal };
        _scroll = new ScrollViewer
        {
            Content = _columns,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        };
        _body = new Grid();
        _body.Children.Add(_scroll);

        _root = new Grid { Padding = new Thickness(AppShortcutsLayout.Padding), RequestedTheme = Theme.ElementTheme };
        _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(AppShortcutsLayout.Header) });
        _root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        _root.Children.Add(header);
        Grid.SetRow(_body, 1);
        _root.Children.Add(_body);
        // 按键在根上统一分发（PreviewKeyDown：焦点在搜索框里也先到这里，同翻译浮窗）
        _root.PreviewKeyDown += OnPreviewKeyDown;
        // 点面板上一行以外的地方 = 留住（行自己先收到按下，记一下）
        _root.AddHandler(UIElement.PointerPressedEvent, new PointerEventHandler((_, _) =>
        {
            if (_rowPressed)
            {
                _rowPressed = false;
                return;
            }

            Stay();
        }), handledEventsToo: true);
        AutomationProperties.SetName(_root, T("App 快捷键"));
        Content = _root;
        SystemBackdrop = new AcrylicBackdrop();
        ExtendsContentIntoTitleBar = true;

        var presenter = OverlappedPresenter.Create();
        presenter.IsAlwaysOnTop = true;
        presenter.IsResizable = false;
        presenter.IsMaximizable = false;
        presenter.IsMinimizable = false;
        presenter.SetBorderAndTitleBar(true, false);
        AppWindow.SetPresenter(presenter);
        AppWindow.IsShownInSwitchers = false;
        // Alt+F4 不真关（关了下次就叫不出来），当成 Esc 收起（同 OverlayWindow R64）
        AppWindow.Closing += (_, args) =>
        {
            args.Cancel = true;
            HidePanel(restoreForeground: true, fades: true);
        };
        _hwnd = (HWND)WinRT.Interop.WindowNative.GetWindowHandle(this);
        Activated += (_, args) =>
        {
            if (args.WindowActivationState == WindowActivationState.Deactivated && _shown && _staying && !_hiding)
            {
                HidePanel(restoreForeground: false, fades: true);
            }
        };
    }

    public bool IsVisible => _shown;

    /// <summary>开着、没拿键盘（按着修饰键弹出来的）。</summary>
    public bool IsPeeking => _shown && !_staying;

    private static void AddAt(Grid grid, FrameworkElement element, int column)
    {
        Grid.SetColumn(element, column);
        grid.Children.Add(element);
    }

    // ---- 出现 / 收起

    /// <summary>换上新读的、出现在鼠标所在屏中央。staying：直接留住（快捷键打开的）；按着修饰键弹的不拿键盘。</summary>
    public void ShowPanel(MenuReader.Result result, IntPtr target, string holdName, bool staying, bool openedByKey)
    {
        Prepare(result, target, holdName, openedByKey);
        Present(staying);
    }

    /// <summary>排好了、还没露面（Prepare 之后、Present / Discard 之前）。</summary>
    public bool IsPrepared => _prepared && !_shown;

    /// <summary>
    /// 换上新读的、在没露面的窗口里排好版（mac AppShortcuts.prepare：按住时到点前在屏外排好，到点只显示——大菜单几百行排版要几百毫秒，
    /// 不挤在弹出来那一下）。窗口先挪到鼠标所在屏中央、改好大小（藏着挪不显示），再同步排一遍版（同 HudFrame.ContentWidth：
    /// 没露过面的窗口 UpdateLayout 照样排，按钮的模板也套上）。
    /// </summary>
    public void Prepare(MenuReader.Result result, IntPtr target, string holdName, bool openedByKey)
    {
        IdleReclaimer.Cancel();
        _target = target;
        _reading = result.Reading;
        _holdName = holdName;
        _openedByKey = openedByKey;
        _held = new HashSet<string>();
        _root.RequestedTheme = Theme.ElementTheme;
        _name.Text = result.AppName.Length > 0 ? result.AppName : Core.L10n.Id("appShortcuts.thisApp", "这个程序");
        _icon.Source = null;
        _icon.Visibility = result.Icon is { Length: > 0 } ? Visibility.Visible : Visibility.Collapsed;
        if (result.Icon is { Length: > 0 } png)
        {
            var image = new BitmapImage { DecodePixelWidth = 56 };
            _icon.Source = image;
            _ = LoadIconAsync(image, png);
        }

        _groups = AppShortcutsLayout.Groups(result.Reading.Shortcuts);
        _found = _groups;
        _keys.Clear();
        _query = string.Empty;
        _selection = null;
        _quietSearch = true;
        _search.Text = string.Empty;
        _quietSearch = false;
        var count = _groups.Sum(group => group.Items.Count);
        _count.Text = T("{0} 个快捷键", count);
        _count.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
        _searchBox.Visibility = count > 0 ? Visibility.Visible : Visibility.Collapsed;
        _unfinished.Visibility = !result.Reading.Finished && count > 0 ? Visibility.Visible : Visibility.Collapsed;

        var display = Displays.AtCursor();
        var scale = display.Scale <= 0 ? 1 : display.Scale;
        var baseWidth = AppShortcutsLayout.BaseWidth(result.Reading.Shortcuts, Measure);
        _layout = _opened = AppShortcutsLayout.Make(AppShortcutsLayout.Lines(_groups), baseWidth, display.Work.Width / scale, display.Work.Height / scale);
        Render();

        var width = MonitorLayout.Pixels(_layout.Width, scale);
        var height = MonitorLayout.Pixels(_layout.Height, scale);
        // 排出来的宽高是客户区：系统的细边框和看不见的拉伸边另外加上（HudFrame.WithFrame），不然右栏的键、最后一行被边框吃掉
        AppWindow.MoveAndResize(HudFrame.WithFrame(this, new RectInt32(
            display.Work.Left + (display.Work.Width - width) / 2, display.Work.Top + (display.Work.Height - height) / 2, width, height)));
        _root.UpdateLayout();
        ScrollToTop();
        _prepared = true;
    }

    /// <summary>把排好的露出来（按住到点时只做这一步）：整块原地淡入，读屏说一声。</summary>
    public void Present(bool staying)
    {
        _prepared = false;
        var count = _groups.Sum(group => group.Items.Count);
        _staying = false;
        _shown = true;
        // 整扇原地淡入，连底板一起（mac OverlayPanel 的入场，2026-12-21 起不下落；搜索、换内容时的重排不动画）
        _revealing = true;
        WindowReveal.WhenDrawn(this, () =>
        {
            if (staying)
            {
                Stay();
            }
            else
            {
                _search.PlaceholderText = T("点这里搜索");
                SetNoActivate(true);
                PInvoke.ShowWindow(_hwnd, (SHOW_WINDOW_CMD)4); // SW_SHOWNOACTIVATE
            }
        }, () => _revealing = false, fades: !PanelStandIn.JustDismissed(this));

        // 弹出来时读屏说「程序名，N 个快捷键」（mac Island.announce）
        Announce(T("{0}，{1} 个快捷键", _name.Text, count));
        Log.Info($"app-shortcuts.show count={count} columns={_layout.Columns.Count} staying={staying}");
    }

    /// <summary>
    /// 留住（点了面板、用快捷键打开的）：拿到前台和键盘（这一下是用户点的，系统让它当前台），松开修饰键不收；焦点进搜索框。
    /// </summary>
    private void Stay()
    {
        if (!_shown || _staying)
        {
            return;
        }

        _staying = true;
        _unwatch();
        SetHeldModifiers(new HashSet<string>());
        _search.PlaceholderText = T("搜索快捷键");
        SetNoActivate(false);
        AppWindow.Show();
        Activate();
        Foreground.Restore(_hwnd);
        DispatcherQueue.TryEnqueue(() => _search.Focus(FocusState.Programmatic));
    }

    /// <summary>排好了没弹（到点前松开、按了别的键，mac releaseSoon）：放掉排好的那些行，排一轮空闲回收。</summary>
    public void Discard()
    {
        if (!IsPrepared)
        {
            return;
        }

        _prepared = false;
        _columns.Children.Clear();
        _rows.Clear();
        _icon.Source = null;
        IdleReclaimer.Schedule();
    }

    /// <summary>
    /// 收起。restoreForeground：留住时拿过前台的，把前台还给那个程序（执行之前、Esc 时）。fades：用户关掉的（Esc、Ctrl+W、松开按住的键、
    /// 按了别的键、点别处、再按一次快捷键）整扇淡出（mac dismiss）；执行一行、关掉这个插件时当场没（mac hide）。
    /// </summary>
    public void HidePanel(bool restoreForeground, bool fades = false)
    {
        if (!_shown)
        {
            return;
        }

        _hiding = true;
        try
        {
            var wasStaying = _staying;
            _shown = false;
            _staying = false;
            _unwatch();
            // 先盖替身、收窗口，再清内容（替身照的是屏幕上此刻的样子）
            PanelStandIn.Hide(this, fades && !_revealing);
            _columns.Children.Clear();
            _rows.Clear();
            _icon.Source = null;
            if (restoreForeground && wasStaying && _target != IntPtr.Zero)
            {
                Foreground.Restore((HWND)_target);
            }

            IdleReclaimer.Schedule();
        }
        finally
        {
            _hiding = false;
        }
    }

    /// <summary>屏幕上这一点（物理像素）在不在面板上（看外面点击的钩子问它）。</summary>
    public bool Contains(int x, int y)
        => PInvoke.GetWindowRect(_hwnd, out var rect) && x >= rect.left && x < rect.right && y >= rect.top && y < rect.bottom;

    /// <summary>
    /// 按着那个键时又按住的修饰键（「Shift」「Alt」）：只亮带着它们的行（mac F2）；空的都亮。亮、暗都是 easeOut 0.12 s（mac Style.Curve.fadeIn）。
    /// 行的透明度只放在合成层上（Motion.EaseOut），XAML 的 Opacity 一直是 1：两份是相乘的，混着用会暗成 0.35 × 0.35。
    /// </summary>
    public void SetHeldModifiers(IReadOnlySet<string> held)
    {
        if (_held.SetEquals(held))
        {
            return;
        }

        _held = held;
        foreach (var (row, item) in _rows.Values)
        {
            Motion.EaseOut(row, AppShortcutsLayout.Lit(item, _holdName, _held) ? 1f : 0.35f, MotionCurves.FadeInSeconds);
        }
    }

    // ---- 排版

    /// <summary>量一段字多宽（13 号，主键 SemiBold）；量不出（还没上过屏）按估的。</summary>
    private double Measure(string text, bool strong)
    {
        _measure.Text = text;
        _measure.FontWeight = strong ? FontWeights.SemiBold : FontWeights.Normal;
        _measure.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
        var width = _measure.DesiredSize.Width;
        return width > 0 ? width : AppShortcutsLayout.Estimate(text, strong);
    }

    private MenuShortcut? ItemAt(MenuLine line)
        => line.Group < _found.Count && line.Item < _found[line.Group].Items.Count ? _found[line.Group].Items[line.Item] : null;

    /// <summary>看得见的各行，按排的先后（↑↓ 走这个顺序）。</summary>
    private List<MenuShortcut> Flat
        => _layout.Columns.SelectMany(column => column).Where(line => line.IsItem).Select(ItemAt).OfType<MenuShortcut>().ToList();

    private void Render()
    {
        _columns.Children.Clear();
        _rows.Clear();
        _body.Children.Clear();
        if (_groups.Count == 0)
        {
            _body.Children.Add(EmptyFor(_reading));
            return;
        }

        if (_found.Count == 0)
        {
            _body.Children.Add(EmptyState.Create(Glyphs.Search, T("没有对上的快捷键"), T("换个词试试；Esc 清空")));
            return;
        }

        _body.Children.Add(_scroll);
        var width = _layout.ColumnWidth;
        for (var index = 0; index < _layout.Columns.Count; index++)
        {
            if (index > 0)
            {
                // 栏间一根发丝线，在间距正中
                _columns.Children.Add(new Border
                {
                    Width = AppShortcutsLayout.Gap,
                    Height = _layout.ContentHeight,
                    VerticalAlignment = VerticalAlignment.Top,
                    Child = new Border
                    {
                        Width = 1,
                        HorizontalAlignment = HorizontalAlignment.Center,
                        Background = Theme.Brush("Kitty.Hairline", Color.FromArgb(20, 0, 0, 0)),
                    },
                });
            }

            var column = new StackPanel { Width = width, VerticalAlignment = VerticalAlignment.Top };
            var lines = _layout.Columns[index];
            for (var position = 0; position < lines.Count; position++)
            {
                if (LineView(lines[position], position == 0) is { } view)
                {
                    column.Children.Add(view);
                }
            }

            _columns.Children.Add(column);
        }

        HighlightSelection(scroll: false);
    }

    private FrameworkElement? LineView(MenuLine line, bool top)
    {
        switch (line.Kind)
        {
            case MenuLineKind.Menu:
                if (line.Group >= _found.Count)
                {
                    return null;
                }

                var heading = new TextBlock
                {
                    Text = line.Flag ? T("{0}（续）", _found[line.Group].Title) : _found[line.Group].Title,
                    FontSize = 11,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = Theme.TertiaryText(),
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    Height = AppShortcutsLayout.RowHeight,
                    Padding = new Thickness(0, 4, 0, 0),
                    Margin = new Thickness(0, top ? 0 : AppShortcutsLayout.GroupGap, 0, 0),
                };
                AutomationProperties.SetHeadingLevel(heading, AutomationHeadingLevel.Level2);
                return heading;
            case MenuLineKind.Submenu:
                if (ItemAt(line) is not { } owner)
                {
                    return null;
                }

                var submenu = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Height = AppShortcutsLayout.RowHeight };
                submenu.Children.Add(new FontIcon
                {
                    Glyph = Glyphs.ChevronDown,
                    FontSize = 8,
                    Foreground = Theme.TertiaryText(),
                    VerticalAlignment = VerticalAlignment.Center,
                });
                submenu.Children.Add(new TextBlock
                {
                    Text = string.Join(" › ", owner.Path),
                    FontSize = 12,
                    FontWeight = FontWeights.Medium,
                    Foreground = Theme.SecondaryText(),
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    VerticalAlignment = VerticalAlignment.Center,
                });
                AutomationProperties.SetHeadingLevel(submenu, AutomationHeadingLevel.Level3);
                return submenu;
            default:
                return ItemAt(line) is { } item ? RowView(item, line.Flag) : null;
        }
    }

    /// <summary>一行：标题（搜到的字黄底），右边快捷键；点它执行。子菜单里的缩进、左边一根引导线。悬停 / 选中是一块中性灰底，左右各探出 6。</summary>
    private Border RowView(MenuShortcut item, bool nested)
    {
        var title = new TextBlock
        {
            Text = item.DisplayTitle,
            FontSize = 13,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };
        if (_query.Length > 0)
        {
            var highlighter = new TextHighlighter { Background = new SolidColorBrush(Color.FromArgb(89, 255, 204, 0)) };
            foreach (var (start, length) in Search.HitRanges(item.DisplayTitle, _query))
            {
                highlighter.Ranges.Add(new TextRange { StartIndex = start, Length = length });
            }

            if (highlighter.Ranges.Count > 0)
            {
                title.TextHighlighters.Add(highlighter);
            }
        }

        var grid = new Grid { ColumnSpacing = AppShortcutsLayout.TitleGap, Padding = new Thickness(nested ? AppShortcutsLayout.Indent : 0, 0, 0, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.Children.Add(title);
        var keys = KeysView(item.Keys);
        Grid.SetColumn(keys, 1);
        grid.Children.Add(keys);
        if (nested)
        {
            // 子菜单的引导线：上下接着下一行，连成一根
            grid.Children.Add(new Border
            {
                Width = 1,
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(4 - AppShortcutsLayout.Indent, 0, 0, 0),
                Background = Theme.Brush("Kitty.Hairline", Color.FromArgb(20, 0, 0, 0)),
            });
        }

        // 悬停底单独一块（左右探到行的边上），进出都是 easeOut 0.10（mac Style.Curve.hover）；选中的底直接画在行上、瞬时
        var hover = new Border
        {
            Margin = new Thickness(-6, 0, -6, 0),
            CornerRadius = Theme.Corner("Kitty.Corner.Control"),
            Background = Theme.Brush("Kitty.Fill.Hover", Theme.Argb(10, 0, 0, 0)),
            IsHitTestVisible = false,
        };
        Microsoft.UI.Xaml.Hosting.ElementCompositionPreview.GetElementVisual(hover).Opacity = 0f;
        var row = new Border
        {
            Child = new Grid { Children = { hover, grid } },
            Height = AppShortcutsLayout.RowHeight,
            Padding = new Thickness(6, 0, 6, 0),
            Margin = new Thickness(-6, 0, -6, 0),
            CornerRadius = Theme.Corner("Kitty.Corner.Control"),
            Background = new SolidColorBrush(Color.FromArgb(0, 0, 0, 0)),
        };
        if (!AppShortcutsLayout.Lit(item, _holdName, _held))
        {
            // 透明度放合成层（见 SetHeldModifiers）；排版时一般都是亮的（刚弹出来、留住后没有按着的修饰键）
            Motion.Fade(row, 0.35f, 0.001);
        }

        AutomationProperties.SetName(row, T("{0}，{1}", item.DisplayTitle, item.Keys));
        row.PointerEntered += (_, _) =>
        {
            if (_selection != item.Id)
            {
                Motion.Hover(hover, true);
            }
        };
        row.PointerExited += (_, _) => Motion.Hover(hover, false);
        row.PointerPressed += (_, _) => _rowPressed = true;
        row.Tapped += (_, args) =>
        {
            args.Handled = true;
            _perform(item);
        };
        _rows[item.Id] = (row, item);
        return row;
    }

    /// <summary>快捷键：「Ctrl+Shift+」次要色、主键主色 SemiBold（在一格里靠左，一栏里的主键对成一列）；两段式的两段间空 6。</summary>
    private static StackPanel KeysView(string keys)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = AppShortcutsLayout.PartGap, VerticalAlignment = VerticalAlignment.Center };
        foreach (var part in keys.Split(' ', StringSplitOptions.RemoveEmptyEntries))
        {
            var (modifiers, key) = MenuText.Split(part);
            var chord = new StackPanel { Orientation = Orientation.Horizontal };
            if (modifiers.Count > 0)
            {
                chord.Children.Add(new TextBlock { Text = string.Join("+", modifiers) + "+", FontSize = 13, Foreground = Theme.SecondaryText() });
            }

            chord.Children.Add(new TextBlock { Text = key, FontSize = 13, FontWeight = FontWeights.SemiBold, MinWidth = AppShortcutsLayout.KeySlot });
            panel.Children.Add(chord);
        }

        AutomationProperties.SetAccessibilityView(panel, AccessibilityView.Raw);
        return panel;
    }

    /// <summary>读不到、一条都没有、没读完（mac E1）。</summary>
    private UIElement EmptyFor(MenuReading reading)
    {
        if (!reading.Finished)
        {
            return EmptyState.Create(Glyphs.Clock, T("这个程序没响应"),
                _openedByKey ? T("过一会儿再试试") : T("过一会儿再按住 {0} 试试", _holdName));
        }

        return reading.Unreadable
            ? EmptyState.Create(Glyphs.Keyboard, T("这个程序没有能读的菜单"), T("网页、新式程序的菜单要打开才建出来，读不到"))
            : EmptyState.Create(Glyphs.Keyboard, T("这个程序的菜单里没有快捷键"), T("有的程序只在窗口里响应快捷键，菜单里看不到"));
    }

    // ---- 搜索、选中

    private MenuSearchKey KeyFor(MenuShortcut item)
    {
        if (!_keys.TryGetValue(item.Id, out var key))
        {
            key = MenuSearchKey.For(item);
            _keys[item.Id] = key;
        }

        return key;
    }

    /// <summary>搜索框改了：重新筛、排进打开时那么大的面板里，选中第一条对上的。</summary>
    private void ApplySearch(string text)
    {
        _query = text.Trim();
        _found = AppShortcutsLayout.Filter(_groups, _query, KeyFor);
        _layout = _query.Length == 0
            ? _opened
            : AppShortcutsLayout.Fitting(AppShortcutsLayout.Lines(_found), _opened.Columns.Count, _opened.Base, _opened.Width, _opened.Height);
        _selection = _query.Length == 0 ? null : _found.FirstOrDefault()?.Items.FirstOrDefault()?.Id;
        Render();
        ScrollToTop();
    }

    /// <summary>换了一批（呼出、搜索）：从头看。一条都没有时滚动区没挂上，下次有了再回。</summary>
    private void ScrollToTop()
    {
        if (_found.Count > 0)
        {
            ScrollHome.Reset(_scroll);
        }
    }

    private void Move(int step)
    {
        var rows = Flat;
        if (rows.Count == 0)
        {
            return;
        }

        var current = _selection is { } id ? rows.FindIndex(item => item.Id == id) : -1;
        var next = current < 0 ? 0 : Math.Clamp(current + step, 0, rows.Count - 1);
        _selection = rows[next].Id;
        HighlightSelection(scroll: true);
        // 焦点一直在搜索框：读屏说出选中的那一项和它的快捷键（mac 5468069d A1）
        Announce(T("{0}，{1}", rows[next].DisplayTitle, rows[next].Keys));
    }

    private void Announce(string text)
    {
        var peer = FrameworkElementAutomationPeer.FromElement(_search) ?? FrameworkElementAutomationPeer.CreatePeerForElement(_search);
        peer?.RaiseNotificationEvent(AutomationNotificationKind.ActionCompleted, AutomationNotificationProcessing.ImportantMostRecent,
            text, "app-shortcuts");
    }

    private void HighlightSelection(bool scroll)
    {
        foreach (var (id, (row, _)) in _rows)
        {
            if (id == _selection && row.Child is Grid content && content.Children[0] is Border hover)
            {
                Motion.Hover(hover, false);
            }

            row.Background = id == _selection
                ? Theme.Brush("Kitty.Fill.Selected", Theme.Argb(0x12, 0, 0, 0))
                : new SolidColorBrush(Color.FromArgb(0, 0, 0, 0));
        }

        if (scroll && _selection is { } selected && _rows.TryGetValue(selected, out var entry) && _layout.Scrolls)
        {
            entry.Row.StartBringIntoView(new BringIntoViewOptions { AnimationDesired = false });
        }
    }

    /// <summary>留住时按了一个组合：列表里有这个组合的那一项（先看得见的、再全部）。</summary>
    private MenuShortcut? ItemForKeys(IReadOnlyList<string> candidates)
        => candidates.Select(keys => Flat.FirstOrDefault(item => item.Keys == keys)
                                     ?? _groups.SelectMany(group => group.Items).FirstOrDefault(item => item.Keys == keys))
            .OfType<MenuShortcut>()
            .FirstOrDefault();

    // ---- 按键（留住时）

    private void OnPreviewKeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (!_staying)
        {
            return;
        }

        var key = (uint)e.Key;
        // 修饰键自己（Ctrl、Alt、Shift、Win 按下）不算
        if (key is 0x10 or 0x11 or 0x12 or 0x5B or 0x5C or (>= 0xA0 and <= 0xA5))
        {
            return;
        }

        var modifiers = HotKeyModifiers.None;
        if (IsDown(VirtualKey.Control))
        {
            modifiers |= HotKeyModifiers.Control;
        }

        if (IsDown(VirtualKey.Menu))
        {
            modifiers |= HotKeyModifiers.Alt;
        }

        if (IsDown(VirtualKey.Shift))
        {
            modifiers |= HotKeyModifiers.Shift;
        }

        if ((modifiers & (HotKeyModifiers.Control | HotKeyModifiers.Alt)) != 0)
        {
            e.Handled = KeyCombo(key, modifiers);
            return;
        }

        switch (e.Key)
        {
            case VirtualKey.Escape:
                e.Handled = true;
                if (_query.Length > 0)
                {
                    _search.Text = string.Empty;
                }
                else
                {
                    HidePanel(restoreForeground: true, fades: true);
                }

                break;
            case VirtualKey.Up:
                e.Handled = true;
                Move(-1);
                break;
            case VirtualKey.Down:
                e.Handled = true;
                Move(1);
                break;
            case VirtualKey.Enter:
                e.Handled = true;
                if (_selection is { } id && Flat.FirstOrDefault(item => item.Id == id) is { } selected)
                {
                    _perform(selected);
                }
                else
                {
                    SystemSound.Beep();
                }

                break;
        }
    }

    /// <summary>
    /// 留住时按的 Ctrl / Alt 组合（mac keyEquivalent）：编辑搜索框的照常给它（Ctrl+W 收起）；列表里有的执行那一项；别的只收起。
    /// Ctrl+Alt 一起（有的键盘布局 AltGr 打字就是它）对不上时照常给搜索框。返回这一下吃没吃掉。
    /// </summary>
    private bool KeyCombo(uint key, HotKeyModifiers modifiers)
    {
        if (AppShortcutsLayout.EditsText(key, modifiers))
        {
            if (key == 0x57 && modifiers == HotKeyModifiers.Control)
            {
                HidePanel(restoreForeground: true, fades: true);
                return true;
            }

            return false;
        }

        if (ItemForKeys(AppShortcutsLayout.Candidates(key, modifiers)) is { } item)
        {
            _perform(item);
            return true;
        }

        if ((modifiers & (HotKeyModifiers.Control | HotKeyModifiers.Alt)) == (HotKeyModifiers.Control | HotKeyModifiers.Alt))
        {
            return false;
        }

        HidePanel(restoreForeground: true, fades: true);
        return true;
    }

    private static bool IsDown(VirtualKey key)
        => Microsoft.UI.Input.InputKeyboardSource.GetKeyStateForCurrentThread(key)
            .HasFlag(Windows.UI.Core.CoreVirtualKeyStates.Down);

    // ---- 窗口样式、图标

    private unsafe void SetNoActivate(bool on)
    {
        var style = GetWindowLong((IntPtr)_hwnd.Value, -20);
        SetWindowLong((IntPtr)_hwnd.Value, -20, on ? style | 0x08000000 : style & ~0x08000000); // WS_EX_NOACTIVATE
    }

    private static async Task LoadIconAsync(BitmapImage image, byte[] bytes)
    {
        try
        {
            using var stream = new InMemoryRandomAccessStream();
            using (var writer = new DataWriter(stream))
            {
                writer.WriteBytes(bytes);
                await writer.StoreAsync();
                await writer.FlushAsync();
                writer.DetachStream();
            }

            stream.Seek(0);
            await image.SetSourceAsync(stream);
        }
        catch (Exception ex)
        {
            Log.Warn($"app-shortcuts.icon-failed {ex.GetType().Name}");
        }
    }

    [System.Runtime.InteropServices.LibraryImport("user32.dll", EntryPoint = "GetWindowLongW", SetLastError = true)]
    private static partial int GetWindowLong(IntPtr hwnd, int index);

    [System.Runtime.InteropServices.LibraryImport("user32.dll", EntryPoint = "SetWindowLongW", SetLastError = true)]
    private static partial int SetWindowLong(IntPtr hwnd, int index, int value);
}
