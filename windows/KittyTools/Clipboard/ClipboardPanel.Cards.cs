// 剪贴板面板的卡片样式（PLAN-v39，mac issue #88 ClipShelfView）：设置 › 剪贴板「面板样式」选「卡片」时，同一块面板换个摆法——
// 窗口贴着鼠标所在屏的工作区底边横跨（OverlayWindow），从上到下三行：对话框长出来的那块（平时 0 高）｜ 顶栏 52（就是列表的底栏挪上来：
// 左边条数 / 提示 / 多选动词，右边 粘贴 · 操作 ｜ 齿轮 图钉；正中是胶囊搜索框 + 范围和收藏夹的标签）｜ 一排卡（ClipShelfView）。
// 状态、菜单、对话框、键盘和列表是同一套（ClipboardPanel.xaml.cs），这里只放卡片样式自己的：换摆法、顶栏的标签和中间那组怎么分、
// ←→ 这些键、菜单摆在哪、开对话框时压暗下面那排卡。
using KittyTools.Core;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;
using Windows.UI;

namespace KittyTools;

public sealed partial class ClipboardPanel
{
    private ClipShelfView? _shelf;
    /// <summary>这一次呼出是不是卡片样式（OnShown 时按设置定）。</summary>
    private bool _cards;
    /// <summary>顶栏正中那一组：搜索框 + 标签。</summary>
    private StackPanel? _shelfMiddle;
    /// <summary>标签那一组（胶囊底）和里面的标签。</summary>
    private Border? _shelfSegment;
    private readonly StackPanel _shelfTabs = new() { Orientation = Orientation.Horizontal, Spacing = ClipShelfLayout.TabSpacing };
    /// <summary>开对话框时压暗下面那排卡（点一下 = 取消）。</summary>
    private Border? _shelfScrim;
    private IReadOnlyList<ShelfTab> _tabs = Array.Empty<ShelfTab>();

    /// <summary>浮层窗口按它摆（底部横跨、不能拖、不能拖边）。</summary>
    internal bool IsCards => _cards;

    private double CardsHeightDip => ClipShelfLayout.Height + (_dialogs.IsOpen ? _dialogs.CardHeight : 0);

    /// <summary>换摆法（列表 ↔ 卡片）：只动这块面板里几样东西摆在哪，状态不动。</summary>
    private void ApplyStyle(bool cards)
    {
        if (cards == _cards)
        {
            return;
        }

        _cards = cards;
        _palette.Close();
        _dialogs.Close();
        _quickLook?.Hide();
        if (cards)
        {
            EnterCards();
        }
        else
        {
            LeaveCards();
        }

        _footerActions = string.Empty;
    }

    private void EnterCards()
    {
        if (_shelf is null)
        {
            _shelf = new ClipShelfView();
            _shelf.ItemTapped += OnItemTapped;
            _shelf.ItemDoubleTapped += index =>
            {
                Select(index, MotionCurve.Instant);
                PasteDefault();
            };
            _shelf.ItemRightTapped += OnItemRightTapped;
            _shelf.ItemDragStarting += OnItemDragStarting;
            _shelf.ItemDropCompleted += result =>
            {
                if (result != Windows.ApplicationModel.DataTransfer.DataPackageOperation.None)
                {
                    CloseUnlessPinned();
                }
            };
            _shelfScrim = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(46, 0, 0, 0)),
                Visibility = Visibility.Collapsed,
            };
            _shelfScrim.Tapped += (_, args) =>
            {
                args.Handled = true;
                _dialogs.Close();
            };
            _shelfSegment = new Border
            {
                CornerRadius = new CornerRadius(16),
                Padding = new Thickness(ClipShelfLayout.SegmentPadding / 2),
                // mac Style.inputFill（0.045 / 0.07）= Windows 的 Kitty.Input
                Background = Theme.Brush("Kitty.Input", Color.FromArgb(11, 0, 0, 0)),
                VerticalAlignment = VerticalAlignment.Center,
                Child = _shelfTabs,
            };
            AutomationProperties.SetName(_shelfSegment, T("范围"));
            _shelfMiddle = new StackPanel
            {
                Orientation = Orientation.Horizontal,
                Spacing = ClipShelfLayout.MiddleGap,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                RenderTransform = new TranslateTransform(),
            };
            Root.SizeChanged += (_, _) => LayoutShelfBar();
            // 顶栏两边实际多宽一变（条数、多选动词、就地提示出来 / 退了）就重分中间那一组（mac onGeometryChange 一直量），
            // 按 ←→ 换卡这种两边不变的不重排
            Footer.Left.SizeChanged += (_, _) => LayoutShelfBar();
            Footer.Right.SizeChanged += (_, _) => LayoutShelfBar();
        }

        // 三行：对话框长出来的那块（*）/ 顶栏 52 / 一排卡 266
        Root.RowDefinitions[0].Height = new GridLength(1, GridUnitType.Star);
        Root.RowDefinitions[1].Height = new GridLength(ClipShelfLayout.BarHeight);
        Root.RowDefinitions[2].Height = new GridLength(ClipShelfLayout.CardHeight + 2 * ClipShelfLayout.StripPadding);
        Root.Children.Remove(SearchLineControl);
        SearchLineControl.SetCapsule(true);
        _shelfMiddle!.Children.Clear();
        _shelfMiddle.Children.Add(SearchLineControl);
        _shelfMiddle.Children.Add(_shelfSegment!);
        Root.Children.Add(_shelfMiddle);
        Grid.SetRow(_shelfMiddle, 1);
        Grid.SetRow(Footer, 1);
        Footer.SetTopBar(true);
        // 左边设了最宽以后要靠左（mac .frame(maxWidth:, alignment: .leading)），不然被居中、往右偏
        Footer.Left.HorizontalAlignment = HorizontalAlignment.Left;
        Grid.SetRow(ListHost, 2);
        ListHost.Children.Remove(_list);
        ListHost.Children.Insert(0, _shelf);
        ListHost.Children.Insert(1, _shelfScrim!);
        // 对话框贴着顶栏上沿往上长（mac DialogOverlay above）：这一层铺满三行、卡顶对齐；压暗的只是下面那排卡
        ListHost.Children.Remove(_dialogs);
        Root.Children.Add(_dialogs);
        Grid.SetRow(_dialogs, 0);
        Grid.SetRowSpan(_dialogs, 3);
        _dialogs.SetCards(true);
    }

    private void LeaveCards()
    {
        Root.RowDefinitions[0].Height = GridLength.Auto;
        Root.RowDefinitions[1].Height = new GridLength(1, GridUnitType.Star);
        Root.RowDefinitions[2].Height = new GridLength(36);
        _shelfMiddle!.Children.Clear();
        Root.Children.Remove(_shelfMiddle);
        SearchLineControl.SetCapsule(false);
        SearchLineControl.Width = double.NaN;
        Root.Children.Insert(0, SearchLineControl);
        Grid.SetRow(SearchLineControl, 0);
        Grid.SetRow(Footer, 2);
        Footer.SetTopBar(false);
        Footer.Left.MaxWidth = double.PositiveInfinity;
        Footer.Left.HorizontalAlignment = HorizontalAlignment.Stretch;
        _shelfLayoutKey = string.Empty;
        Grid.SetRow(ListHost, 1);
        ListHost.Children.Remove(_shelf!);
        ListHost.Children.Remove(_shelfScrim!);
        ListHost.Children.Insert(0, _list);
        Root.Children.Remove(_dialogs);
        ListHost.Children.Add(_dialogs);
        _dialogs.SetCards(false);
    }

    /// <summary>
    /// ←→ 换卡（到头不绕，第一张按 ← 不动、勾着的也不清）、Shift+←→ 扩展多选、↑↓ 吞掉、Home / End 第一张 / 最后一张（不带动画），
    /// Ctrl+←→、Shift+Tab 换顶栏的标签（mac D1 D2 + S1：⌘↑ ⌘↓ / ⌘← ⌘→ 换成 Windows 的 Home / End、Ctrl+←→）。
    /// 搜索框里挪光标只剩鼠标（同 mac：←→ 归卡）。返回 true = 处理了。
    /// </summary>
    private bool HandleCardKey(KeyRoutedEventArgs e, bool control, bool shift)
    {
        switch (e.Key)
        {
            case VirtualKey.Left or VirtualKey.Right when IsDown(VirtualKey.Menu):
            {
                // 搜索词里挪光标（←→ 归卡了）：Alt+←→ 按词跳（mac 卡片样式里是 ⌥←→），带 Shift 连选中一起
                e.Handled = true;
                var text = SearchBox.Text;
                var caret = SearchBox.SelectionStart + (e.Key == VirtualKey.Right ? SearchBox.SelectionLength : 0);
                var target = SearchWordBoundary(text, caret, e.Key == VirtualKey.Right);
                if (shift)
                {
                    var anchor = e.Key == VirtualKey.Right ? SearchBox.SelectionStart : SearchBox.SelectionStart + SearchBox.SelectionLength;
                    SearchBox.Select(Math.Min(anchor, target), Math.Abs(target - anchor));
                }
                else
                {
                    SearchBox.Select(target, 0);
                }

                return true;
            }

            case VirtualKey.Left when control:
                e.Handled = true;
                CycleTab(-1);
                return true;
            case VirtualKey.Right when control:
                e.Handled = true;
                CycleTab(1);
                return true;
            case VirtualKey.Tab when shift:
                e.Handled = true;
                CycleTab(1);
                return true;
            case VirtualKey.Left:
                e.Handled = true;
                MoveSelection(-1, shift, e.KeyStatus.WasKeyDown, wraps: false);
                return true;
            case VirtualKey.Right:
                e.Handled = true;
                MoveSelection(1, shift, e.KeyStatus.WasKeyDown, wraps: false);
                return true;
            case VirtualKey.Up or VirtualKey.Down:
                e.Handled = true;
                return true;
            case VirtualKey.Home or VirtualKey.End when _visible.Count > 0:
            {
                e.Handled = true;
                // 一下跳几千张：不带动画，多选取消
                var index = e.Key == VirtualKey.End ? _visible.Count - 1 : 0;
                _browsing = true;
                _checked.Clear();
                SetViewChecked(null);
                Select(index, MotionCurve.Instant);
                var entry = _visible[index];
                ScreenReader.AnnounceSettled(this, () => ClipRowView.TitleText(entry),
                    () => entry.Kind switch { ClipKind.Image => null, ClipKind.Files => T("文件"), _ => T("文本") });
                return true;
            }

            default:
                return false;
        }
    }

    /// <summary>从 caret 往前 / 往后跳到下一个词的边上（空白隔开的词；中文没有空白时一下跳到头）。</summary>
    internal static int SearchWordBoundary(string text, int caret, bool forward)
    {
        var at = Math.Clamp(caret, 0, text.Length);
        if (forward)
        {
            while (at < text.Length && char.IsWhiteSpace(text[at]))
            {
                at++;
            }

            while (at < text.Length && !char.IsWhiteSpace(text[at]))
            {
                at++;
            }
        }
        else
        {
            while (at > 0 && char.IsWhiteSpace(text[at - 1]))
            {
                at--;
            }

            while (at > 0 && !char.IsWhiteSpace(text[at - 1]))
            {
                at--;
            }
        }

        return at;
    }

    /// <summary>多选勾选变了：两种样子里建好的那几行 / 几张跟着换。</summary>
    private void SetViewChecked(IReadOnlySet<long>? checkedIds)
    {
        if (_cards)
        {
            _shelf?.SetChecked(checkedIds);
        }
        else
        {
            _list.SetChecked(checkedIds);
        }
    }

    /// <summary>开着对话框时压暗下面那排卡（列表样式是对话框那一层自己压暗）。</summary>
    private void SetShelfScrim(bool shows)
    {
        if (_shelfScrim is { } scrim)
        {
            scrim.Visibility = shows && _cards ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    // ---- 顶栏的标签（mac ShelfTab，#88 S1）

    /// <summary>重摆标签：全部 · 收藏 · 各个收藏夹 · 片段，停着的那个强调色 0.14 底；放不下的收进「更多 ▾」（LayoutShelfBar 定）。</summary>
    private void UpdateShelfTabs()
    {
        if (!_cards || _shelfSegment is null)
        {
            return;
        }

        var groups = Store?.Groups.OrderBy(group => group.Position).Select(group => group.Id).ToList() ?? new List<string>();
        _tabs = ClipShelfLayout.Tabs(_mode, groups);
        var current = ClipShelfLayout.Current(_scope, _groupFilterId, groups);
        _shelfTabs.Children.Clear();
        foreach (var tab in _tabs)
        {
            _shelfTabs.Children.Add(TabButton(tab, tab == current));
        }

        _shelfSegment.Visibility = _tabs.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        _shelfLayoutKey = string.Empty;
        LayoutShelfBar();
    }

    private Button TabButton(ShelfTab tab, bool on)
    {
        var accent = Theme.AccentColor;
        var content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, VerticalAlignment = VerticalAlignment.Center };
        content.Children.Add(new FontIcon { Glyph = TabGlyph(tab), FontSize = 12, VerticalAlignment = VerticalAlignment.Center });
        content.Children.Add(new TextBlock
        {
            Text = TabTitle(tab),
            // mac 13 → Windows 14（PLAN-v7 §2.1 的换算）
            FontSize = 14,
            FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal,
            MaxWidth = 120,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        });
        var button = new Button
        {
            Content = content,
            Height = 26,
            Padding = new Thickness(11, 0, 11, 0),
            CornerRadius = new CornerRadius(13),
            BorderThickness = new Thickness(0),
            IsTabStop = false,
            Foreground = on ? new SolidColorBrush(Theme.AccentTextColor) : Theme.SecondaryText(),
            Background = new SolidColorBrush(on ? Color.FromArgb(36, accent.R, accent.G, accent.B) : Microsoft.UI.Colors.Transparent),
            Tag = tab,
        };
        Plain(button);
        AutomationProperties.SetName(button, TabTitle(tab));
        AutomationProperties.SetItemStatus(button, on ? T("已选中") : string.Empty);
        button.Click += (_, _) => SelectTab(tab);
        return button;
    }

    /// <summary>
    /// 标签、「更多 ▾」是 mac 的 .plain 按钮：悬停、按下时底和字都不变（系统按钮模板的悬停会把粉底品牌字换成灰底主文字色）。
    /// 照 WinUI 的轻量样式写法，把这几种状态的画刷都设成按钮自己现在的。
    /// </summary>
    private static void Plain(Button button)
    {
        foreach (var state in new[] { "PointerOver", "Pressed" })
        {
            button.Resources["ButtonBackground" + state] = button.Background;
            button.Resources["ButtonForeground" + state] = button.Foreground;
            button.Resources["ButtonBorderBrush" + state] = button.Background;
        }
    }

    private string TabTitle(ShelfTab tab) => tab.GroupId is { } id
        ? Store?.GroupName(id) ?? T("收藏夹")
        : tab.Scope switch
        {
            ClipScope.Favorites => L10n.Id("clipboard.scope.favorites", "收藏"),
            ClipScope.Snippets => L10n.Id("clipboard.scope.snippets", "片段"),
            _ => L10n.Id("clipboard.scope.all", "全部"),
        };

    private static string TabGlyph(ShelfTab tab) => tab.GroupId is not null
        ? Glyphs.Folder
        : tab.Scope switch
        {
            ClipScope.Favorites => Glyphs.Star,
            ClipScope.Snippets => Glyphs.Snippet,
            _ => Glyphs.Paste,
        };

    /// <summary>点一个标签：范围换范围（收藏夹筛选清掉），收藏夹 = 收藏里按这个收藏夹筛（Windows 的收藏夹筛选挂在「收藏」范围上）。</summary>
    private void SelectTab(ShelfTab tab)
    {
        _palette.Close();
        if (tab.GroupId is { } id)
        {
            _scope = ClipScope.Favorites;
            _groupFilterId = id;
            RefreshGroups();
            Refresh(restart: true);
        }
        else
        {
            _groupFilterId = null;
            SetScope(tab.Scope);
        }

        FocusSearch();
    }

    /// <summary>Shift+Tab、Ctrl+←→：前后换标签（到头绕回去）；读屏说出新标签（mac 097a3c80）。</summary>
    private void CycleTab(int offset)
    {
        var groups = Store?.Groups.Select(group => group.Id).ToList() ?? new List<string>();
        var current = ClipShelfLayout.Current(_scope, _groupFilterId, groups);
        var next = ClipShelfLayout.Cycle(_tabs, current, offset);
        if (next == current)
        {
            return;
        }

        SelectTab(next);
        ScreenReader.AnnounceSettled(this, () => TabTitle(next), () => null);
    }

    /// <summary>
    /// 顶栏中间那一组怎么分、摆在哪（mac ClipShelfView.middle / middleShift）：量左右两边实际多宽，标签先全摆，放不下从后往前把收藏夹收进「更多 ▾」，
    /// 还放不下整组收成写着当前标签的一个按钮；剩下的给搜索框（160–440）；正中会压到两边时往空的那边挪。
    /// </summary>
    private void LayoutShelfBar()
    {
        if (!_cards || _shelfMiddle is null || _shelfSegment is null)
        {
            return;
        }

        var panel = Root.ActualWidth > 0 ? Root.ActualWidth : 1454;
        var infinite = new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity);
        Footer.Right.Measure(infinite);
        var right = Footer.Right.DesiredSize.Width;
        // 左边最多让到中间那一组剩最窄（再放不下截「已选 N 条」那一排）
        Footer.Left.MaxWidth = Math.Max(0, panel - 2 * ClipShelfLayout.BarPadding - right - 2 * ClipShelfLayout.Gutter - ClipShelfLayout.MiddleMin);
        Footer.Left.Measure(infinite);
        var left = Math.Min(Footer.Left.DesiredSize.Width, Footer.Left.MaxWidth);
        // 宽度、标签、停着的那个都没变：不重排（不拆「更多 ▾」，开着的菜单不被关掉）
        var key = $"{panel:F0}|{left:F0}|{right:F0}|{_tabs.Count}|{_scope}|{_groupFilterId}";
        if (key == _shelfLayoutKey)
        {
            return;
        }

        _shelfLayoutKey = key;

        // 先把被「更多」收掉的按钮放回来量宽
        var buttons = _shelfTabs.Children.OfType<Button>().Where(button => button.Tag is ShelfTab).ToList();
        foreach (var extra in _shelfTabs.Children.OfType<Button>().Where(button => button.Tag is not ShelfTab).ToList())
        {
            _shelfTabs.Children.Remove(extra);
        }

        var widths = new List<double>();
        foreach (var button in buttons)
        {
            button.Visibility = Visibility.Visible;
            button.Measure(infinite);
            widths.Add(button.DesiredSize.Width);
        }

        var groupIndexes = Enumerable.Range(0, _tabs.Count).Where(index => _tabs[index].GroupId is not null).ToHashSet();
        var groups = Store?.Groups.Select(group => group.Id).ToList() ?? new List<string>();
        var current = Math.Max(0, _tabs.ToList().IndexOf(ClipShelfLayout.Current(_scope, _groupFilterId, groups)));
        var available = panel - 2 * ClipShelfLayout.BarPadding - left - right - 2 * ClipShelfLayout.Gutter;
        var (search, shown, more) = ClipShelfLayout.Middle(available, widths, groupIndexes, current);
        SearchLineControl.Width = search;
        for (var index = 0; index < buttons.Count; index++)
        {
            buttons[index].Visibility = shown.Contains(index) ? Visibility.Visible : Visibility.Collapsed;
        }

        if (more && buttons.Count > 0)
        {
            _shelfTabs.Children.Add(MoreButton(shown.Count == 0, current, Enumerable.Range(0, _tabs.Count).Where(index => !shown.Contains(index)).ToList()));
        }

        _shelfMiddle.Measure(infinite);
        var middle = _shelfMiddle.DesiredSize.Width;
        if (_shelfMiddle.RenderTransform is TranslateTransform shift)
        {
            shift.X = ClipShelfLayout.MiddleShift(panel, left, right, middle);
        }
    }

    /// <summary>上一次排顶栏中间那一组时的宽度和标签（LayoutShelfBar 看它跳过没变的）。</summary>
    private string _shelfLayoutKey = string.Empty;

    /// <summary>「更多 ▾」（整组收起时写当前标签的名字）：点开是系统菜单，勾着现在停着的那个。</summary>
    private Button MoreButton(bool collapsedAll, int current, IReadOnlyList<int> hidden)
    {
        var accent = Theme.AccentColor;
        var on = hidden.Contains(current);
        var title = collapsedAll ? TabTitle(_tabs[current]) : T("更多");
        var menu = new MenuFlyout();
        foreach (var index in hidden)
        {
            var tab = _tabs[index];
            var item = new ToggleMenuFlyoutItem { Text = TabTitle(tab), IsChecked = index == current };
            item.Click += (_, _) => SelectTab(tab);
            menu.Items.Add(item);
        }

        var button = new Button
        {
            Content = new TextBlock
            {
                Text = $"{title} ▾",
                FontSize = 14,
                FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal,
                MaxWidth = 140,
                TextTrimming = TextTrimming.CharacterEllipsis,
            },
            Height = 26,
            Padding = new Thickness(9, 0, 9, 0),
            CornerRadius = new CornerRadius(13),
            BorderThickness = new Thickness(0),
            IsTabStop = false,
            Foreground = on ? new SolidColorBrush(Theme.AccentTextColor) : Theme.SecondaryText(),
            Background = new SolidColorBrush(on ? Color.FromArgb(36, accent.R, accent.G, accent.B) : Microsoft.UI.Colors.Transparent),
            Flyout = menu,
        };
        Plain(button);
        AutomationProperties.SetName(button, title);
        return button;
    }

    /// <summary>
    /// 三个菜单在卡片样式里摆在哪（mac ClipShelfView.menus）：都从顶栏往下落在卡上（8.5 行放得下，不用长高）；
    /// 筛选面板左缘对着搜索框，Ctrl+K 右缘对着「操作 Ctrl+K」的键帽，收藏夹列表对着多选的「收藏夹…」。
    /// </summary>
    private void AnchorShelfPalette(string kind)
    {
        // 上沿在顶栏底边往上 6（mac top = barHeight − 6）：菜单在下面那排卡那一行里，往上伸 6
        _palette.VerticalAlignment = VerticalAlignment.Top;
        if (kind == "actions")
        {
            _palette.HorizontalAlignment = HorizontalAlignment.Right;
            _palette.Margin = new Thickness(0, -6, ActionsRightInset(), 0);
            return;
        }

        FrameworkElement? anchor = kind == "groups" ? _groupsVerb : SearchLineControl;
        var x = anchor is null ? 12 : anchor.TransformToVisual(ListHost).TransformPoint(new Windows.Foundation.Point(0, 0)).X;
        _palette.HorizontalAlignment = HorizontalAlignment.Left;
        _palette.Margin = new Thickness(Math.Max(12, x - (kind == "groups" ? 8 : 0)), -6, 0, 0);
    }

    /// <summary>
    /// Ctrl+K 菜单的右缘对着「操作 Ctrl+K」键帽的右缘（mac：⌘K 右缘对着键帽）：按钮右边减它自己的右内边距 4，换算成离 ListHost 右边多远。
    /// 量不到（还没排版）时按 86（mac 的常数）。列表样式同样用它。
    /// </summary>
    private double ActionsRightInset()
    {
        if (_actionsVerb is not { ActualWidth: > 0 } verb || ListHost.ActualWidth <= 0)
        {
            return 86;
        }

        var left = verb.TransformToVisual(ListHost).TransformPoint(new Windows.Foundation.Point(0, 0)).X;
        return Math.Max(0, ListHost.ActualWidth - (left + verb.ActualWidth - 4));
    }
}
