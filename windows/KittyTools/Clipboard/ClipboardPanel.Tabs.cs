// 剪贴板面板的范围标签（PLAN-v48，照 mac Clipboard/ClipTabs.swift；卡片样式那一排 PLAN-v39 先做的，从 ClipboardPanel.Cards.cs 挪过来）：
// 全部 · 收藏 · 各个收藏夹（按拖动顺序）· 片段，一排胶囊底的分段。卡片样式一直摆在顶栏的搜索框右边；列表样式在 设置 › 剪贴板
// 「搜索框右边显示收藏和收藏夹」开着时摆在搜索线右边（默认关）——两种样式是同一组控件，每次呼出时按设置摆（ApplyListTabs）。
// 点一下、Ctrl+← Ctrl+→、Shift+Tab 换；放不下的（从后往前的收藏夹，再放不下整组）收进「更多 ▾」（Core ClipShelfLayout.Middle）；
// 右键一个标签是「管理收藏夹…」（这一排不放「+」）。摆着这一排时（TabsShown）范围和收藏夹不出粉色标签，Tab 筛选里也不列。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Windows.System;
using Windows.UI;

namespace KittyTools;

public sealed partial class ClipboardPanel
{
    /// <summary>标签那一组（胶囊底）和里面的一排；第一次要摆时建，之后在搜索线和顶栏之间挪。</summary>
    private Border? _tabSegment;
    private readonly StackPanel _tabRow = new() { Orientation = Orientation.Horizontal, Spacing = ClipShelfLayout.TabSpacing };
    private IReadOnlyList<ShelfTab> _tabs = Array.Empty<ShelfTab>();

    /// <summary>列表样式的搜索线右边摆着标签（mac listTabs；OnShown 时按设置定）。</summary>
    private bool _listTabs;

    /// <summary>摆着的是哪几个标签、停在哪个：没变就不重建（每次刷新列表都问一遍）。</summary>
    private string _tabsKey = string.Empty;

    /// <summary>上一次停在哪个标签：换了的那一下，新旧两格的粉底一起淡变。</summary>
    private ShelfTab? _shownTab;

    /// <summary>上一次排搜索线右边那组时的宽度和标签（LayoutListTabs 看它跳过没变的）。</summary>
    private string _listLayoutKey = string.Empty;

    /// <summary>这块面板上摆着范围标签（mac tabsShown）：卡片样式一直有，列表样式看设置。</summary>
    private bool TabsShown => _cards || _listTabs;

    private Border TabSegment
    {
        get
        {
            if (_tabSegment is null)
            {
                _tabSegment = new Border
                {
                    CornerRadius = new CornerRadius(16),
                    Padding = new Thickness(ClipShelfLayout.SegmentPadding / 2),
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = _tabRow,
                };
                AutomationProperties.SetName(_tabSegment, T("范围"));
                // 列表面板拖宽拖窄：重分一次（卡片样式自己跟着顶栏分，LayoutShelfBar）
                SearchLineControl.SizeChanged += (_, _) => LayoutListTabs();
            }

            return _tabSegment;
        }
    }

    /// <summary>每次呼出时按设置摆（mac AppDelegate 呼出前设 listTabs）：列表样式开着就放到搜索线右边，别的时候那里空着。</summary>
    private void ApplyListTabs(bool on)
    {
        _listTabs = on;
        SearchLineControl.SetTrailing(on && !_cards ? TabSegment : null);
        // 外观、强调色可能在收起期间换过：按新颜色重建一次，这一次不淡入
        _tabsKey = string.Empty;
        _shownTab = null;
    }

    private List<string> GroupIds() => Store?.Groups.OrderBy(group => group.Position).Select(group => group.Id).ToList() ?? new List<string>();

    private ShelfTab CurrentTab() => ClipShelfLayout.Current(_scope, _groupFilterId, GroupIds());

    /// <summary>重摆标签：停着的那个强调色 0.14 底；放不下的收进「更多 ▾」。换了范围、收藏夹增删改名挪位置（自己改的、同步来的）都到这里。</summary>
    private void UpdateTabs()
    {
        if (!TabsShown)
        {
            return;
        }

        var groups = Store?.Groups.OrderBy(group => group.Position).ToList() ?? new List<ClipGroup>();
        var ids = groups.Select(group => group.Id).ToList();
        var current = ClipShelfLayout.Current(_scope, _groupFilterId, ids);
        var names = string.Join("\n", groups.Select(group => group.Id + "\t" + group.Name));
        var key = $"{_mode}|{current}|{names}";
        if (key == _tabsKey)
        {
            return;
        }

        // 换了标签：新的那格的底淡进来、旧的那格淡出去（mac）；第一次摆、呼出时重建的不带
        var before = _shownTab;
        _tabsKey = key;
        _shownTab = current;
        _tabs = ClipShelfLayout.Tabs(_mode, ids);
        // mac Style.inputFill（0.045 / 0.07）= Windows 的 Kitty.Input
        TabSegment.Background = Theme.Brush("Kitty.Input", Color.FromArgb(11, 0, 0, 0));
        TabSegment.Visibility = _tabs.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        _tabRow.Children.Clear();
        foreach (var tab in _tabs)
        {
            _tabRow.Children.Add(TabButton(tab, tab == current, fades: before is not null && before != current && (tab == current || tab == before)));
        }

        _shelfLayoutKey = string.Empty;
        _listLayoutKey = string.Empty;
        LayoutShelfBar();
        LayoutListTabs();
    }

    /// <summary>对话框开着时标签点不动、变淡（mac ClipTabs .disabled(dialog != nil)）：点一下会重搜列表、把焦点从对话框里抢走。</summary>
    private void SetTabsEnabled(bool enabled)
    {
        if (_tabSegment is { } segment)
        {
            segment.IsHitTestVisible = enabled;
            segment.Opacity = enabled ? 1 : 0.35;
        }
    }

    private Button TabButton(ShelfTab tab, bool on, bool fades)
    {
        StackPanel Label(bool lit)
        {
            var ink = PillInk(lit);
            var label = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 5, Margin = new Thickness(11, 0, 11, 0), VerticalAlignment = VerticalAlignment.Center };
            label.Children.Add(new FontIcon { Glyph = TabGlyph(tab), FontSize = 12, Foreground = ink, VerticalAlignment = VerticalAlignment.Center });
            label.Children.Add(new TextBlock
            {
                Text = TabTitle(tab),
                FontSize = 14,
                Foreground = ink,
                FontWeight = lit ? FontWeights.SemiBold : FontWeights.Normal,
                MaxWidth = 120,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
            });
            return label;
        }

        var button = Pill(Label(on), on, fades ? Label(!on) : null);
        button.Tag = tab;
        AutomationProperties.SetName(button, TabTitle(tab));
        AutomationProperties.SetItemStatus(button, on ? T("已选中") : string.Empty);
        button.Click += (_, _) => SelectTab(tab);
        // 改名、删除、排序都在「管理收藏夹」里（mac contextMenu）；新建从 Ctrl+K「移到收藏夹 › 新建收藏夹…」
        button.RightTapped += (_, args) =>
        {
            args.Handled = true;
            var manage = new MenuFlyoutItem { Text = T("管理收藏夹…") };
            manage.Click += (_, _) => ShowManageGroups();
            var menu = new MenuFlyout();
            menu.Items.Add(manage);
            menu.ShowAt(button, new FlyoutShowOptions { Position = args.GetPosition(button) });
        };
        return button;
    }

    /// <summary>一格的字色：停着的是强调色字。</summary>
    private static Brush PillInk(bool on) => on ? new SolidColorBrush(Theme.AccentTextColor) : Theme.SecondaryText();

    /// <summary>
    /// 一格的外形（标签、「更多 ▾」共用）：高 26 的胶囊；停着的强调色字 + 0.14 底。before = 这一格刚换过来 / 刚离开时它原来的字：
    /// 底、字色、粗细一起 snap 淡过去（mac ClipTabs 整排一条 .animation(snap)）。
    /// </summary>
    private static Button Pill(FrameworkElement label, bool on, FrameworkElement? before)
    {
        var accent = Theme.AccentColor;
        var fades = before is not null && MotionCurves.Effective(MotionCurve.Snap, Motion.Reduced) is not null;
        var fill = new Border
        {
            CornerRadius = new CornerRadius(13),
            Background = new SolidColorBrush(Color.FromArgb(36, accent.R, accent.G, accent.B)),
            // 刚离开的那格留着底淡出去；下次换标签时整排重建，不用收
            Visibility = on || fades ? Visibility.Visible : Visibility.Collapsed,
        };
        var content = new Grid();
        content.Children.Add(fill);
        content.Children.Add(label);
        if (fades && before is { } old)
        {
            // 装在画布里：原来的字不撑开这一格（量宽按现在的字）
            old.Height = 26;
            old.VerticalAlignment = VerticalAlignment.Top;
            var layer = new Canvas { IsHitTestVisible = false };
            layer.Children.Add(old);
            content.Children.Add(layer);
            SpokenGroup.Silence(layer);
        }

        var button = new Button
        {
            Content = content,
            Height = 26,
            Padding = new Thickness(0),
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            VerticalContentAlignment = VerticalAlignment.Stretch,
            CornerRadius = new CornerRadius(13),
            BorderThickness = new Thickness(0),
            IsTabStop = false,
            Foreground = PillInk(on),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
        };
        Plain(button);
        if (fades)
        {
            Motion.FadeUp(label, MotionCurve.Snap);
            Motion.FadeTo(before!, 0f, MotionCurve.Snap);
            if (on)
            {
                Motion.FadeUp(fill, MotionCurve.Snap);
            }
            else
            {
                Motion.FadeTo(fill, 0f, MotionCurve.Snap);
            }
        }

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
            _ => Glyphs.TrayFull,
        };

    /// <summary>点一个标签：范围换范围（收藏夹筛选清掉），收藏夹 = 范围「全部」里按这个收藏夹筛（mac selectTab）。</summary>
    private void SelectTab(ShelfTab tab)
    {
        _palette.Close();
        _groupFilterId = tab.GroupId;
        SetScope(tab.Scope);
        FocusSearch();
    }

    /// <summary>Shift+Tab、Ctrl+←→：前后换标签（到头绕回去）；读屏说出新标签（mac 097a3c80）。只剩片段时一个标签都没有：不动。</summary>
    private void CycleTab(int offset)
    {
        var current = CurrentTab();
        var next = ClipShelfLayout.Cycle(_tabs, current, offset);
        if (next == current)
        {
            return;
        }

        SelectTab(next);
        ScreenReader.AnnounceSettled(this, () => TabTitle(next), () => null);
    }

    /// <summary>
    /// 换标签的键（mac：⌘← ⌘→、⇧Tab）：Ctrl+← Ctrl+→ 前后换、Shift+Tab 往后换。在隧道阶段接走（OnPreviewKeyDown），搜索框不按词跳；
    /// 搜索词里跳到头尾用 Home / End。返回 true = 处理了。
    /// </summary>
    private bool HandleTabKey(KeyRoutedEventArgs e, bool control, bool shift)
    {
        var offset = e.Key switch
        {
            VirtualKey.Left when control => -1,
            VirtualKey.Right when control => 1,
            VirtualKey.Tab when shift => 1,
            _ => 0,
        };
        if (offset == 0)
        {
            return false;
        }

        e.Handled = true;
        CycleTab(offset);
        return true;
    }

    /// <summary>
    /// 搜索线右边那组怎么收（mac ClipboardPanelView.searchBar）：线头和左右内边距之外的宽给输入框（连粉色标签）和标签分，输入框至少留 260。
    /// 宽度、标签都没变时不动（不拆「更多 ▾」，开着的菜单不被关掉）。
    /// </summary>
    private void LayoutListTabs()
    {
        if (!_listTabs || _cards || _tabSegment is null)
        {
            return;
        }

        var line = SearchLineControl.ActualWidth > 0 ? SearchLineControl.ActualWidth : PanelMetrics.DefaultPanelWidth;
        var key = $"{line:F0}|{_tabsKey}";
        if (key == _listLayoutKey)
        {
            return;
        }

        _listLayoutKey = key;
        ArrangeTabs(ClipShelfLayout.ListRoom(line));
    }

    /// <summary>
    /// 标签先全摆，搜索框分不到 260 时从后往前把收藏夹收进「更多 ▾」，还放不下整组收成写着当前标签的一个按钮（Core Middle）。
    /// available 是搜索框和标签一共多宽；返回搜索框该多宽（卡片样式按它设，列表样式的输入框自己占剩下的）。
    /// </summary>
    private double ArrangeTabs(double available)
    {
        // 先把被「更多」收掉的放回来量宽
        foreach (var extra in _tabRow.Children.OfType<Button>().Where(button => button.Tag is not ShelfTab).ToList())
        {
            _tabRow.Children.Remove(extra);
        }

        var infinite = new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity);
        var buttons = _tabRow.Children.OfType<Button>().ToList();
        var widths = new List<double>();
        foreach (var button in buttons)
        {
            button.Visibility = Visibility.Visible;
            button.Measure(infinite);
            widths.Add(button.DesiredSize.Width);
        }

        var groupIndexes = Enumerable.Range(0, _tabs.Count).Where(index => _tabs[index].GroupId is not null).ToHashSet();
        var current = Math.Max(0, _tabs.ToList().IndexOf(CurrentTab()));
        var (search, shown, more) = ClipShelfLayout.Middle(available, widths, groupIndexes, current);
        for (var index = 0; index < buttons.Count; index++)
        {
            buttons[index].Visibility = shown.Contains(index) ? Visibility.Visible : Visibility.Collapsed;
        }

        if (more && buttons.Count > 0)
        {
            _tabRow.Children.Add(MoreButton(shown.Count == 0, current, Enumerable.Range(0, _tabs.Count).Where(index => !shown.Contains(index)).ToList()));
        }

        return search;
    }

    /// <summary>「更多 ▾」（整组收起时写当前标签的名字）：点开是系统菜单，勾着现在停着的那个。</summary>
    private Button MoreButton(bool collapsedAll, int current, IReadOnlyList<int> hidden)
    {
        var on = hidden.Contains(current);
        var title = collapsedAll ? TabTitle(_tabs[current]) : T("更多");
        var menu = new MenuFlyout();
        foreach (var index in hidden)
        {
            var tab = _tabs[index];
            var item = new ToggleMenuFlyoutItem { Text = TabTitle(tab), IsChecked = index == current };
            item.Click += (_, _) =>
            {
                // 系统点一下先自己翻勾；勾只跟着停在哪个标签走（点的就是当前这个时菜单不重建，不改回来下次打开就没勾了）
                item.IsChecked = index == current;
                SelectTab(tab);
            };
            menu.Items.Add(item);
        }

        var button = Pill(new TextBlock
        {
            Text = $"{title} ▾",
            FontSize = 14,
            FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal,
            MaxWidth = 140,
            Margin = new Thickness(9, 0, 9, 0),
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        }, on, before: null);
        button.Flyout = menu;
        AutomationProperties.SetName(button, title);
        return button;
    }
}
