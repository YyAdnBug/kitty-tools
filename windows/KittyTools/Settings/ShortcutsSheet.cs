// 快捷键速查表（PLAN-v8 第 4 批 H8，照 mac 的 Settings/ShortcutsSheet.swift）：设置各页标题下面一行「查看全部快捷键…」，
// 点开是一个对话框：左栏按设置页分类（20 的家族色块 + 页名，顶上搜索框），右边只列选中那一类的几组（家族色块 + 组名，键帽）。
// 从哪一页点开就停在哪一类；搜索框一打开就有焦点，打字跨类找（说明、按键、组名都算），Esc 先清空搜索再关。
// 全局快捷键从 SettingsDefaults 实时读（当前设的组合，设了这个动作的鼠标键接在后面，都没有写「未设置」）；面板里的按键散在各面板的按键处理里、
// 没有集中定义，就集中写在本文件的 AllGroups 里，每组注明对应的代码。**改了面板按键要同步这里。**
// 只列开着的功能、添加了的插件（PLAN-v48，mac groups(enabled:)）：关着的那几组不列，指向关着的功能的那几行（Needs）也去掉；
// 剪贴板关着、只剩片段时剪贴板那一组换成片段的名字和图标（SnippetsOnly）。
// 英文界面（PLAN-v37 B）：页名、组名、每一行的说明和带汉字的键（「空格」「Ctrl+单击」）**存中文、显示时 T**（同 mac 的
// LocalizedStringResource）：搜索（PLAN-v37 C 的 Filter）拿中文原文 + 当前语言 + 英文去对。英文在 L10nTable.Settings.cs。
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI.Text;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Input;
using Windows.System;
using Windows.UI;

namespace KittyTools;

/// <summary>
/// 一行：几种按法（每种是「Ctrl+C」这样用 + 连起来的一个组合）和它做什么。Needs：指向别的功能的那一行（剪贴板的 Ctrl+T 翻译、启动器的 cb / fy），
/// 那个功能关着时不列（mac Entry.needs）。Name：说明里 {0} 那一格填的名字，已经按界面语言（系统命令一条一行，名字从 SystemCommands 来）。
/// </summary>
internal sealed record ShortcutEntry(IReadOnlyList<string> Keys, string Text, Feature? Needs = null, string? Name = null)
{
    /// <summary>显示的那句（界面语言）。</summary>
    public string Shown => Name is null ? T(Text) : Text.Length == 0 ? Name : T(Text, Name);

    public ShortcutEntry(string key, string text, Feature? needs = null)
        : this(new[] { key }, text, needs)
    {
    }

    public ShortcutEntry(string key, string other, string text, Feature? needs = null)
        : this(new[] { key, other }, text, needs)
    {
    }
}

/// <summary>
/// 一组：属于哪一页、组名、家族色、符号、这一组的全局快捷动作、面板里的按键。Owners：归哪几个功能，有一个开着就列（mac Group.features）；
/// null = 看那一页的功能（通用不归哪个功能、一直列）。Always：不管开没开都列（mac Group.always：刘海岛那组有一行说的是全 App 的提示）。
/// </summary>
internal sealed record ShortcutGroup(
    string Page, string Title, string Family, string Glyph, IReadOnlyList<string> Globals, IReadOnlyList<ShortcutEntry> Entries,
    IReadOnlyList<Feature>? Owners = null, bool Always = false);

internal static class ShortcutsSheet
{
    /// <summary>左栏的分类（就是设置页）：列得出组的那几页（mac sections(groups)），按 AllPages 的先后。</summary>
    private static (string Page, string Title, string Glyph)[] Pages(List<ShortcutGroup> groups)
        => AllPages.Where(item => groups.Any(group => group.Page == item.Page)).ToArray();

    private static readonly (string Page, string Title, string Glyph)[] AllPages =
    {
        ("clipboard", "剪贴板", FeatureIcons.Clipboard),
        // 剪贴板关着、只剩片段时剪贴板那一组归到这里（SnippetsOnly）
        ("snippets", SnippetsTitle, FeatureIcons.Snippets),
        ("launcher", "启动器", FeatureIcons.Launcher),
        ("translate", "翻译", FeatureIcons.Translate),
        ("screenshot", "截图", FeatureIcons.Screenshot),
        ("record", "录制", FeatureIcons.Record),
        ("notes", "便签", FeatureIcons.Notes),
        ("reminders", "提醒", FeatureIcons.Reminders),
        ("statusScreen", "状态屏", FeatureIcons.StatusScreen),
        ("windowSwitcher", "窗口切换器", FeatureIcons.DockPreview),
        ("keepAwake", "保持唤醒", FeatureIcons.KeepAwake),
        ("appShortcuts", "App 快捷键", FeatureIcons.AppShortcuts),
        ("windowLayout", "窗口布局", WindowLayoutGlyphs.Plugin),
        ("island", "刘海岛", FeatureIcons.Island),
        ("general", "通用", FeatureIcons.General),
    };

    /// <summary>「片段」当页名、组名时英文是复数 Snippets（同设置的页名）；种类「片段」是单数。</summary>
    private const string SnippetsTitle = "片段";

    private static string TitleShown(string title) => title == SnippetsTitle ? L10n.Id("settings.page.snippets", title) : T(title);

    /// <summary>页头：40 色块 + 标题 + 说明（mac ShortcutsSheet.header）。</summary>
    private static UIElement Header()
    {
        var header = new Grid { ColumnSpacing = 12 };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var tile = KindTile.Create("shortcut", FeatureIcons.Hotkeys, 40);
        tile.VerticalAlignment = VerticalAlignment.Top;
        header.Children.Add(tile);
        var text = new StackPanel { Spacing = 2 };
        text.Children.Add(new TextBlock { Text = T("快捷键速查"), FontSize = 20, FontWeight = FontWeights.SemiBold });
        text.Children.Add(new TextBlock
        {
            Text = T("标着「全局」的在任何程序里都能按，可到 设置 › 快捷键 里改；其余是面板和设置窗里的按键。"),
            FontSize = 13,
            Foreground = Theme.SecondaryText(),
            TextWrapping = TextWrapping.Wrap,
        });
        Grid.SetColumn(text, 1);
        header.Children.Add(text);
        AutomationProperties.SetName(header, T("快捷键速查"));
        AutomationProperties.SetHeadingLevel(header, Microsoft.UI.Xaml.Automation.Peers.AutomationHeadingLevel.Level1);
        return header;
    }

    private static WeakReference<ListView>? _opened;

    /// <summary>--motion-screen-test 用：开着的那张换到第几类。</summary>
    internal static void SelectForProbe(int index)
    {
        if (_opened is not null && _opened.TryGetTarget(out var list))
        {
            list.SelectedIndex = index;
        }
    }

    /// <summary>在设置窗上弹出速查表，停在 <paramref name="page"/> 那一类（不是这几类的停在第一类）。</summary>
    public static async Task ShowAsync(XamlRoot root, string? page)
    {
        var groups = Groups();
        var pages = Pages(groups);
        var selected = pages.Any(item => item.Page == page) ? page! : pages[0].Page;
        var search = new TextBox { PlaceholderText = T("搜索快捷键"), Margin = new Thickness(0, 0, 0, 8) };
        AutomationProperties.SetName(search, T("搜索快捷键"));
        var list = PageList(pages);
        _opened = new WeakReference<ListView>(list);

        var left = new Grid { Width = 168 };
        left.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        left.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        left.Children.Add(search);
        var sliding = Sliding(list);
        Grid.SetRow(sliding, 1);
        left.Children.Add(sliding);

        // 组和组之间 18（mac VStack spacing）
        var right = new StackPanel { Spacing = 18, Padding = new Thickness(16, 0, 0, 14) };
        var scroll = EdgeScroll.ToRightEdge(new ScrollViewer { Content = right, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
        // 高跟着窗口（mac sheetHeight：min(520, max(360, 可用高 − 16))，这里的可用高去掉页头和按钮条约 150）
        var available = root.Size.Height > 0 ? root.Size.Height - 150 : 440;
        var body = new Grid { Width = 680, Height = Math.Min(520, Math.Max(360, available - 16)), ColumnSpacing = 8 };
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        body.Children.Add(left);
        Grid.SetColumn(scroll, 1);
        body.Children.Add(scroll);

        // 换一类、开始搜和清空搜索从顶上看起，搜索中接着打字不回顶（mac .id(searching ? "搜索" : 那一类)）
        string? place = null;
        void Render()
        {
            right.Children.Clear();
            var query = search.Text.Trim();
            if (place != (place = query.Length > 0 ? string.Empty : selected))
            {
                scroll.ChangeView(null, 0, null, disableAnimation: true);
            }

            var shown = query.Length == 0
                ? groups.Where(group => group.Page == selected).ToList()
                : groups.Select(group => Filter(group, query)).OfType<ShortcutGroup>().ToList();
            if (shown.Count == 0)
            {
                // 正中一句（mac overlay Text）
                right.Children.Add(new TextBlock
                {
                    Text = T("没有匹配的快捷键"),
                    Foreground = Theme.SecondaryText(),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 120, 0, 0),
                });
                return;
            }

            foreach (var group in shown)
            {
                right.Children.Add(GroupView(group));
            }
        }

        list.SelectedIndex = Array.FindIndex(pages, item => item.Page == selected);
        list.SelectionChanged += (_, _) =>
        {
            if (list.SelectedItem is FrameworkElement { Tag: string tag })
            {
                selected = tag;
                search.Text = string.Empty;
                Render();
            }
        };
        search.TextChanged += (_, _) =>
        {
            // 搜着时跨类列出、左栏不标选中；清空了回到原来那一类（同 mac）
            var index = search.Text.Trim().Length == 0 ? Array.FindIndex(pages, item => item.Page == selected) : -1;
            if (list.SelectedIndex != index)
            {
                list.SelectedIndex = index;
            }

            Render();
        };
        // Esc 先清空搜索，再关（ContentDialog 自己的 Esc 在这之后）；↑↓ 换类（PLAN-v23 L2，mac 搜索框里 ↑↓ 换类），搜索中不动；
        // Enter 没搜时同「完成」（对话框的默认按钮），搜索中不做事（mac command）。
        search.PreviewKeyDown += (_, args) =>
        {
            if (args.Key == VirtualKey.Escape && search.Text.Length > 0)
            {
                search.Text = string.Empty;
                args.Handled = true;
            }
            else if (search.Text.Trim().Length > 0)
            {
                args.Handled = args.Key is VirtualKey.Up or VirtualKey.Down or VirtualKey.Enter;
            }
            else if (args.Key is VirtualKey.Up or VirtualKey.Down)
            {
                var current = Array.FindIndex(pages, item => item.Page == selected);
                list.SelectedIndex = Math.Clamp(current + (args.Key == VirtualKey.Up ? -1 : 1), 0, pages.Length - 1);
                args.Handled = true;
            }
        };
        Render();

        var dialog = new ContentDialog
        {
            RequestedTheme = Theme.ElementTheme,
            Title = Header(),
            Content = body,
            CloseButtonText = T("完成"),
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = root,
        };
        // ContentDialog 默认最宽 548，装不下两栏。
        dialog.Resources["ContentDialogMaxWidth"] = 760.0;
        dialog.Opened += (_, _) => search.Focus(FocusState.Programmatic);
        await dialog.ShowAsync();
    }

    /// <summary>--ui-snapshots：搜不到时的空状态 + 剪贴板那一类的几组（不弹对话框）。</summary>
    internal static FrameworkElement ProbeView()
    {
        var panel = new StackPanel { Spacing = 18, Padding = new Thickness(16, 0, 8, 8) };
        panel.Children.Add(EmptyState.Create(Glyphs.Search, T("没有匹配的快捷键"), T("换个关键词试试")));
        foreach (var group in Groups().Where(group => group.Page == "clipboard"))
        {
            panel.Children.Add(GroupView(group));
        }

        return panel;
    }

    /// <summary>--ui-snapshots（0.1.1 功能图标）：左栏五类 + 右边 <paramref name="page"/> 那一类的几组（不弹对话框）。</summary>
    internal static FrameworkElement ProbeSheet(string page)
    {
        var groups = Groups();
        var pages = Pages(groups);
        var list = PageList(pages);
        list.SelectedIndex = Array.FindIndex(pages, item => item.Page == page);
        var right = new StackPanel { Spacing = 18, Padding = new Thickness(16, 0, 8, 8) };
        foreach (var group in groups.Where(group => group.Page == page))
        {
            right.Children.Add(GroupView(group));
        }

        var body = new Grid { ColumnSpacing = 8, Padding = new Thickness(16) };
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(168) });
        body.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        body.Children.Add(Sliding(list));
        Grid.SetColumn(right, 1);
        body.Children.Add(right);
        return body;
    }

    /// <summary>左栏：分类列表和垫在它后面那块选中的灰。搜索中没有选中的，灰的那块淡掉。</summary>
    private static Grid Sliding(ListView list)
    {
        var fill = new Border
        {
            Background = Theme.Brush("Kitty.Fill.Selected", Theme.Argb(18, 0, 0, 0)),
            CornerRadius = new CornerRadius(4),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            VerticalAlignment = VerticalAlignment.Top,
            Margin = new Thickness(4, 0, 4, 0),
            Opacity = 0,
            IsHitTestVisible = false,
        };
        var host = new Grid { Children = { fill, list } };
        void Follow(bool slides)
        {
            if (list.SelectedIndex < 0 || list.ContainerFromIndex(list.SelectedIndex) is not FrameworkElement { ActualHeight: > 0 } row)
            {
                fill.Opacity = 0;
                return;
            }

            // 行上下各留 2（系统那一格的底也是这么缩的）
            var top = row.TransformToVisual(host).TransformPoint(default).Y + 2;
            fill.Height = Math.Max(0, row.ActualHeight - 4);
            Motion.SlideTo(fill, 0, top, slides && fill.Opacity > 0 ? MotionCurve.Snap : MotionCurve.Instant);
            fill.Opacity = 1;
        }

        list.SelectionChanged += (_, _) => Follow(slides: true);
        list.LayoutUpdated += Placed;
        list.Loaded += (_, _) =>
        {
            // 窗口最矮时这一列自己滚：灰的那块跟着
            if (FindScroll(list) is { } scroll)
            {
                scroll.ViewChanged += (_, _) => Follow(slides: false);
            }
        };
        return host;

        // 行排好以后摆一次
        void Placed(object? sender, object args)
        {
            if (list.SelectedIndex >= 0 && list.ContainerFromIndex(list.SelectedIndex) is FrameworkElement { ActualHeight: > 0 })
            {
                list.LayoutUpdated -= Placed;
                Follow(slides: false);
            }
        }
    }

    private static ScrollViewer? FindScroll(DependencyObject from)
    {
        for (var index = 0; index < VisualTreeHelper.GetChildrenCount(from); index++)
        {
            var child = VisualTreeHelper.GetChild(from, index);
            if ((child as ScrollViewer ?? FindScroll(child)) is { } found)
            {
                return found;
            }
        }

        return null;
    }

    /// <summary>左栏的分类列表：家族色块 + 名字，Tag 是页名。</summary>
    private static ListView PageList((string Page, string Title, string Glyph)[] pages)
    {
        // 打开就在那儿：不要列表自带的「一行行从下面淡进来」（mac 没有）
        var list = new ListView { SelectionMode = ListViewSelectionMode.Single, ItemContainerTransitions = new() };
        // 选中的是一块中性灰，换类时滑过去（mac matchedGeometryEffect，snap）：系统那一格的选中底、左边的竖条都不画，自己在行后面垫一块
        var clear = new SolidColorBrush(Microsoft.UI.Colors.Transparent);
        foreach (var key in new[] { "ListViewItemBackgroundSelected", "ListViewItemBackgroundSelectedPointerOver", "ListViewItemBackgroundSelectedPressed" })
        {
            list.Resources[key] = clear;
        }

        list.Resources["ListViewItemSelectionIndicatorVisualEnabled"] = false;
        foreach (var (tag, title, glyph) in pages)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, Tag = tag };
            row.Children.Add(KindTile.Create(tag, glyph, 20));
            row.Children.Add(new TextBlock { Text = TitleShown(title), VerticalAlignment = VerticalAlignment.Center });
            AutomationProperties.SetName(row, TitleShown(title));
            list.Items.Add(row);
        }

        return list;
    }

    /// <summary>
    /// 搜索：说明、按键、组名里都要有每一个词；整组标题命中就整组留着。
    /// 搜索中英都认（PLAN-v37 C，mac ShortcutsSheet.matching）：组名、说明、动作名都拿当前语言 + 中文原文 + 英文去对（L10n.SearchText；
    /// 交进来的是中文原文，显示时才翻）。
    /// </summary>
    private static ShortcutGroup? Filter(ShortcutGroup group, string query)
    {
        var words = query.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var title = L10n.SearchText(group.Title);
        bool Hits(string text) => words.All(word => (title + " " + text).Contains(word, StringComparison.OrdinalIgnoreCase));
        if (Hits(string.Empty))
        {
            return group;
        }

        var globals = group.Globals.Where(action => Hits(L10n.SearchText(GlobalTitle(action)) + " " + string.Join(' ', GlobalPresses(action)))).ToList();
        var entries = group.Entries.Where(entry => Hits(L10n.SearchText(entry.Text) + " " + entry.Name + " " + string.Join(' ', entry.Keys))).ToList();
        return globals.Count + entries.Count == 0 ? null : group with { Globals = globals, Entries = entries };
    }

    /// <summary>一组：20 的家族色块 + 组名，下面一张卡里一行一个（全局快捷键排最前），行间细线（mac GroupCard）。</summary>
    private static StackPanel GroupView(ShortcutGroup group)
    {
        var panel = new StackPanel { Spacing = 8 };
        var header = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        header.Children.Add(KindTile.Create(group.Family, group.Glyph, 20));
        header.Children.Add(new TextBlock
        {
            Text = TitleShown(group.Title),
            FontWeight = FontWeights.SemiBold,
            FontSize = Theme.FontSize("Kitty.FontSize.Body"),
            VerticalAlignment = VerticalAlignment.Center,
        });
        panel.Children.Add(header);
        var rows = new StackPanel();
        void Add(Grid row)
        {
            if (rows.Children.Count > 0)
            {
                rows.Children.Add(new Border { Height = 1, Margin = new Thickness(12, 0, 12, 0), Background = Theme.Brush("Kitty.Hairline", Theme.Argb(20, 0, 0, 0)) });
            }

            rows.Children.Add(row);
        }

        foreach (var action in group.Globals)
        {
            Add(Row(SettingsDefaults.RowTitleShown(action), GlobalPresses(action), global: true));
        }

        foreach (var entry in group.Entries)
        {
            Add(Row(entry.Shown, entry.Keys.Select(Shown).ToList(), global: false));
        }

        panel.Children.Add(new Border
        {
            Child = rows,
            Background = SettingsUi.BoxBackground(),
            BorderBrush = Theme.Brush("Kitty.Hairline", Theme.Argb(20, 0, 0, 0)),
            BorderThickness = new Thickness(1),
            CornerRadius = Theme.Corner("Kitty.Corner.Card"),
        });
        return panel;
    }

    /// <summary>一行：左边说明（全局的后面带一枚「全局」小牌），右边键帽；几种按法之间用「/」隔开。</summary>
    private static Grid Row(string text, IReadOnlyList<string>? keys, bool global)
    {
        var row = new Grid { ColumnSpacing = 12, Padding = new Thickness(12, 6, 12, 6), MinHeight = 30 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var label = new TextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            FontSize = Theme.FontSize("Kitty.FontSize.Body"),
            VerticalAlignment = VerticalAlignment.Center,
        };
        label.Text = text;
        if (global)
        {
            // 「全局」小牌跟在名字后面，隔 6（mac：10 号半粗、二级字色、浅底圆角）；名字给「剩下的宽」，长了自己换行，不把右边的键帽挤出去
            var line = new Grid { ColumnSpacing = 6, HorizontalAlignment = HorizontalAlignment.Left };
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            line.Children.Add(label);
            var badge = new Border
            {
                Child = new TextBlock { Text = T("全局"), FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = Theme.SecondaryText() },
                Background = Theme.Brush("Kitty.Fill.Control", Theme.Argb(15, 0, 0, 0)),
                CornerRadius = new CornerRadius(3),
                Padding = new Thickness(5, 0, 5, 1),
                VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(badge, 1);
            line.Children.Add(badge);
            row.Children.Add(line);
        }
        else
        {
            row.Children.Add(label);
        }

        var keysPanel = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
        if (keys is null || keys.Count == 0)
        {
            // 面板里的那几行没有键帽是本来就不用按键（状态屏「用鼠标按住提示」那一行，mac 同样）；全局动作没有是没设。
            keysPanel.Children.Add(new TextBlock
            {
                Text = global ? T("未设置") : string.Empty,
                FontSize = Theme.FontSize("Kitty.FontSize.Meta"),
                Foreground = Theme.SecondaryText(),
            });
        }
        else
        {
            for (var index = 0; index < keys.Count; index++)
            {
                if (index > 0)
                {
                    keysPanel.Children.Add(new TextBlock
                    {
                        Text = "/",
                        Foreground = Theme.SecondaryText(),
                        VerticalAlignment = VerticalAlignment.Center,
                    });
                }

                keysPanel.Children.Add(KeyCap.Combo(Split(keys[index])));
            }
        }

        Grid.SetColumn(keysPanel, 1);
        row.Children.Add(keysPanel);
        AutomationProperties.SetName(
            row, keys is null || keys.Count == 0 ? global ? T("{0}，未设置", text) : text : T("{0}，{1}", text, string.Join(T(" 或 "), keys)));
        return row;
    }

    /// <summary>「Ctrl+Shift+S」拆成每个键一个键帽；「+」本身（放大字号那种）不拆。</summary>
    private static IEnumerable<string> Split(string combo)
        => combo.Length > 1 && combo.Contains('+') && !combo.EndsWith("++", StringComparison.Ordinal)
            ? combo.Split('+')
            : new[] { combo };

    /// <summary>全局动作的名字（中文原文，搜索用；显示的是 SettingsDefaults.RowTitleShown）。</summary>
    private static string GlobalTitle(string action) => SettingsDefaults.RowTitle(action);

    /// <summary>键帽上带汉字的（「空格」「Ctrl+单击」「未设置」）显示时翻；「Ctrl+C」这种原样（不去查表）。</summary>
    private static string Shown(string key) => key.Any(c => c is >= '\u4e00' and <= '\u9fff') ? T(key) : key;

    /// <summary>这个全局动作现在设的组合（「Alt+C」），没设返回空。</summary>
    private static string GlobalKeys(string action)
    {
        var binding = SettingsDefaults.EffectiveBinding(SettingsService.Current, action);
        return binding.VirtualKey == 0 ? string.Empty : HotKeyRules.Display(binding.VirtualKey, binding.Modifiers);
    }

    /// <summary>这个全局动作的几种按法：快捷键，和设了它的鼠标键（设置 › 快捷键「鼠标按键」，PLAN-v56；mac 速查表同）。一种都没有是空的。</summary>
    private static List<string> GlobalPresses(string action)
    {
        var presses = MouseButtonRules.KeysOf(action, MouseButtonsHost.Bindings).ToList();
        if (GlobalKeys(action) is { Length: > 0 } keys)
        {
            presses.Insert(0, keys);
        }

        return presses;
    }

    /// <summary>截图时的键（PLAN-v18 S3，设置 › 快捷键「截图时」能改）：现在的键，清除了写「未设置」。</summary>
    private static string Shot(string id) => ShotKeys.Current(id, SettingsService.Current.ScreenshotKeys)?.Display ?? "未设置"; // 存中文，键帽显示时 Shown 翻

    private static ShortcutEntry ScrollRow(string id, string text)
        => ShotKeys.Current(id, SettingsService.Current.ScreenshotKeys) is { } key
            ? new ShortcutEntry(key.Display, "Shift+" + key.Display, text)
            : new ShortcutEntry("未设置", text);

    /// <summary>十一种工具：都是默认的 1–0、M 时照旧两行加局部放大一行（它怎么拖和别的不一样，单说一句），改过就逐个列。</summary>
    private static IEnumerable<ShortcutEntry> ShotToolRows()
    {
        var stored = SettingsService.Current.ScreenshotKeys;
        if (ShotKeys.ToolsAreDefault(stored))
        {
            return new ShortcutEntry[]
            {
                new(new[] { "1", "2", "3", "4", "5" }, "矩形 · 椭圆 · 箭头 · 直线 · 画笔"),
                new(new[] { "6", "7", "8", "9", "0" }, "荧光笔 · 文字 · 序号 · 打码 · 聚光灯（再按一次收起工具）"),
                new(Shot("magnifier"), "局部放大：按住要放大的地方，拖到哪镜片放哪；单击就在原处放大"),
            };
        }

        return ShotKeys.Tools.Select(entry => new ShortcutEntry(Shot(entry.Id), entry.Title));
    }

    /// <summary>
    /// 只列开着的功能（mac groups(enabled:)）：归关着的功能、没添加的插件的组不列；列出来的组里，关着的功能的全局键、指向它的那几行（Needs）也去掉。
    /// </summary>
    private static List<ShortcutGroup> Groups()
    {
        var clipboard = Features.IsOn(Feature.Clipboard);
        return AllGroups()
            .Where(group => group.Always || (group.Owners is { } owners ? owners.Any(Features.IsOn) : Features.ForPage(group.Page) is not { } owner || Features.IsOn(owner)))
            .Select(group => group.Page == "clipboard" && !clipboard ? SnippetsOnly(group) : group)
            .Select(group => group with
            {
                Globals = group.Globals.Where(Features.IsOnFor).ToList(),
                Entries = group.Entries.Where(entry => entry.Needs is not { } needs || Features.IsOn(needs)).ToList(),
            })
            .ToList();
    }

    /// <summary>剪贴板那一组只剩片段：组名、图标、颜色、归哪一页换成片段的；筛选面板只剩形态和来源、Ctrl+, 去的是 设置 › 片段，这两行换说法。</summary>
    private static ShortcutGroup SnippetsOnly(ShortcutGroup group) => new("snippets", SnippetsTitle, "snippets", FeatureIcons.Snippets, group.Globals,
        group.Entries.Select(entry => entry.Keys[0] switch
        {
            "Tab" => new ShortcutEntry("Tab", "打开 / 关闭筛选面板（形态、来源）"),
            "Ctrl+," => new ShortcutEntry("Ctrl+,", "打开 设置 › 片段"),
            _ => entry,
        }).ToList());

    /// <summary>全部的组（按页排好），不管开没开。面板里的按键照各面板的按键处理抄过来，改了那边要同步这里。</summary>
    private static List<ShortcutGroup> AllGroups() => new()
    {
        // Clipboard/ClipboardPanel.xaml.cs 的 OnKeyDown / OnKeyUp、ClipDialogs.cs 的管理收藏夹。片段用同一块面板：剪贴板、片段哪个开着都列。
        new("clipboard", "剪贴板", "clipboard", FeatureIcons.Clipboard, new[] { HotKeyActions.Clipboard, HotKeyActions.PasteNext, HotKeyActions.Snippets }, new ShortcutEntry[]
        {
            new("Enter", "粘贴选中的条目（双击同样，设置里可改成点一下就粘贴；多选时全是文本合并、全是文件一起粘贴，其余依次粘贴）"),
            new("Shift+Enter", "粘贴为纯文本（打开「默认粘贴为纯文本」后是保留格式粘贴）"),
            new("Ctrl+Enter", "Ctrl+C", "只复制，不粘贴"),
            new("Ctrl+1–9", "直接粘贴第 1–9 条"),
            new("Ctrl", "按住一会儿，前 9 行右边浮出 1–9 的键帽"),
            new("↑↓", "移动选中，透镜跟着走"),
            new("Shift+↑↓", "从选中的那条起整段多选"),
            new("Ctrl+单击", "Shift+单击", "多选：逐条勾选 / 选一段"),
            new("Tab", "打开 / 关闭筛选面板（范围、收藏夹、类型、来源）", Feature.Clipboard),
            new("Shift+Tab", "在 全部 / 收藏 / 片段 之间切换", Feature.Clipboard),
            new("Ctrl+K", "→", "打开 / 关闭操作菜单（→ 要在搜索词末尾按；在「移到收藏夹 ›」上按 → 或 Enter 进去）"),
            new("←", "操作菜单开着、过滤词为空时回上一级 / 关掉它"),
            new("Backspace", "搜索框为空时：选中最后一个筛选标签，再按一次删掉"),
            new("空格", "Ctrl+Y", "放大预览 / 收回（空格要在搜索框没有字时按）"),
            new("Ctrl+T", "翻译（文本，或识别出文字的图片）", Feature.Translate),
            new("Ctrl+O", "打开链接 / 用默认程序打开文件"),
            new("Ctrl+R", "在资源管理器中显示（文件）"),
            new("Ctrl+Shift+C", "复制文件路径（多个按换行分开）"),
            new("Ctrl+D", "收藏 / 取消收藏（取消时也移出收藏夹）", Feature.Clipboard),
            new("Ctrl+E", "编辑"),
            new("Ctrl+N", "新建片段", Feature.Snippets),
            new("Delete", "删除选中的（管理收藏夹里是 Ctrl+Delete，条目留在收藏里）"),
            new("Ctrl+Z", "撤销（删除、删收藏夹，以及取消收藏后会被清理的；收起面板前可以一步步连着撤）"),
            new("Ctrl+A", "全选（搜索框为空时）"),
            new("Ctrl+P", "固定 / 取消固定（固定后点面板外面不收起）"),
            new("Ctrl+,", "打开 设置 › 剪贴板"),
            new("Esc", "逐级退出：放大预览、菜单、对话框、待删标签、搜索词、多选，最后关闭（固定着也关）"),
            new("Ctrl+W", "关闭（固定着也关；对话框开着时先关对话框）"),
            new("↑↓", "Enter", "管理收藏夹里：选择 / 给选中的改名（双击同样；输入框里有字时 Enter 是新建）", Feature.Clipboard),
        }, new[] { Feature.Clipboard, Feature.Snippets }),

        // Launcher/LauncherPanel.xaml.cs 的 OnKeyDown，各键做什么在 LauncherModel（PLAN-v9-launcher K1–K9）。
        new("launcher", "启动器", "launcher", FeatureIcons.Launcher, new[] { HotKeyActions.Launcher }, new ShortcutEntry[]
        {
            new("Enter", "打开选中项（计算结果是粘贴，find 搜到的文件是在资源管理器中显示）；关机、结束进程这类要再按一次确认"),
            new("Ctrl+Enter", "在资源管理器中显示（计算结果只复制，网址用别的浏览器打开，quit 里是强制退出）"),
            new("Alt+Enter", "在资源管理器里搜索输入的字"),
            new("Shift+Enter", "用兜底搜索在网上搜输入的字"),
            new("Ctrl+Shift+Enter", "以管理员身份运行（应用）"),
            new("Tab", "补全到搜索框（计算结果接着算，文件夹接着往下找）"),
            new(new[] { "Shift+Tab", "Ctrl+↑", "Backspace" }, "列文件夹时：回到上一级（Backspace 要在路径末尾的 \\ 后面按）"),
            new("Ctrl+Shift+.", "列文件夹时：显示 / 不显示隐藏的项目"),
            new("Ctrl+C", "复制路径、网址或结果"),
            new("Ctrl+Shift+C", "网址复制为 Markdown 链接"),
            new("Ctrl+D", "加入 / 取消收藏（最多 8 个）"),
            new("Ctrl+Alt+↑↓", "调整收藏的顺序"),
            new("Ctrl+Delete", "从「常用」里移除选中的一项（Ctrl+Z 撤销）"),
            new("Ctrl+K", "打开操作菜单（光标在末尾时按 → 也行；右键是同一份）"),
            new("Ctrl+E", "编辑选中的脚本（自带的命令没有文件，不能改）"),
            new("Ctrl+1–9", "打开第 1–9 项"),
            new("Ctrl", "按住一会儿，前 9 行右边换成 Ctrl+1–9 的键帽；按住 Ctrl / Alt / Shift 时选中行写着松手前按 Enter 会做什么"),
            new("↑↓", "移动选中（到头从另一头接着）"),
            new("Ctrl+,", "打开 设置 › 启动器"),
            new("Esc", "先关菜单、撤掉等确认的那一下，再清空搜索，最后收起；脚本的全文 / 输出那一页回到结果（还在跑就停掉）"),
            // 脚本的全文、全部输出是面板里的一页（LauncherPanel.HandlePageKey）
            new("Enter", "脚本全文那一页：看过了，运行；输出那一页：粘贴全部输出（Ctrl+C 复制）"),
            new("↑↓", "脚本全文 / 输出那一页：滚动正文（PageUp / PageDown 一屏）"),
            new("Ctrl+R", "脚本输出那一页：用同样的参数再跑一次"),
            new("Ctrl+W", "收起"),
        }),

        // Core/LauncherCommands.cs、WebSearch.cs。
        new("launcher", "启动器 · 输入", "launcher", Glyphs.PickText, Array.Empty<string>(), new ShortcutEntry[]
        {
            new("空格", "开头打一个空格：搜文件"),
            new("open", "find", "搜文件并打开 / 在资源管理器中显示（后面不打字列最近打开的）"),
            new("cb", "在剪贴板历史里搜", Feature.Clipboard),
            new("sn", "在片段里搜", Feature.Snippets),
            new("fy", "翻译输入的文字", Feature.Translate),
            // PLAN-v41 R208（mac 第七轮体检 N3）：计算那一行也算时区和日期（Core TimeQuery）；例子都要真能认出来（TimeQueryTests）
            new("Enter", "时区和日期：直接输「东京时间」「伦敦 3pm 是北京几点」「今天 + 30 天」「12月25日 星期几」，Enter 粘贴结果"),
            new(new[] { "g", "bing", "bd", "gh" }, "关键词 + 空格 + 要搜的字：网页搜索（设置 › 启动器 里能加能改）"),
        }),

        // Launcher/SystemCommands.cs（一条一行，不能撤销的写明要再按一次）、LauncherModel.RunTarget。在启动器里打关键词，中文名、拼音也行。
        new("launcher", "系统命令", "launcher", Glyphs.Shutdown, Array.Empty<string>(), SystemCommands.Items()
            .Select(item => new ShortcutEntry(new[] { item.Subtitle },
                SystemCommands.Confirmation(item.Target) is null ? string.Empty : "{0}（再按一次 Enter 确认）", Name: item.Title))
            .Concat(new ShortcutEntry[]
            {
                new("quit", "列出正在运行的应用：Enter 退出（关窗口），Ctrl+Enter 强制退出（再按一次确认）"),
                new("hide", "列出正在运行的应用：Enter 最小化，Ctrl+Enter 强制退出（再按一次确认）"),
                new("forcequit", "列出正在运行的应用：Enter 强制退出（再按一次确认）"),
                new("kill", "列出后台进程：Enter 结束（再按一次确认）；「kill :3000」按端口找"),
                new("port", "列出在监听的端口：Enter 结束占着它的进程（有窗口的程序是退出）"),
                new("ip", "本机的局域网 / 内网地址和外网地址（外网要联网查）：Enter 粘贴，Ctrl+Enter 只复制"),
                new("currency", "汇率换算；也可以直接输「100 美元 转 日元」（要联网取汇率）"),
            }).ToList()),

        // Translate/TranslateWindow.cs 的 OnRootPreviewKeyDown / OnSourceKeyDown（PLAN-v9-translate K1–K6，照 mac 速查表的「翻译」）。
        new("translate", "翻译", "translate", FeatureIcons.Translate,
            new[]
            {
                HotKeyActions.SelectionTranslate, HotKeyActions.InputTranslate, HotKeyActions.TranslateReplace,
                HotKeyActions.ScreenshotTranslate,
            },
            new ShortcutEntry[]
            {
                new("Enter", "翻译"),
                new(new[] { "Shift+Enter", "Ctrl+Enter" }, "换行"),
                new("Ctrl+R", "重新翻译"),
                new("Ctrl+D", "收藏这次翻译"),
                new("Ctrl+1–9", "复制第 1–9 个结果"),
                new("Ctrl+H", "打开 / 关闭翻译历史"),
                new("Ctrl+P", "固定 / 取消固定浮窗（固定后点别处不收起）"),
                new(new[] { "Ctrl+=", "Ctrl+-", "Ctrl+0" }, "放大 / 缩小 / 还原字号"),
                new("Ctrl+,", "打开 设置 › 翻译"),
                new(new[] { "Esc", "Ctrl+W" }, "关闭（固定着也关；历史开着时 Esc 先关历史）"),
            }),

        // TranslateHistoryView.cs 的 HandleKey（历史开着时先给它）。
        new("translate", "翻译 · 历史", "translate", Glyphs.History, Array.Empty<string>(), new ShortcutEntry[]
        {
            new("↑↓", "移动选中"),
            new("Enter", "重新翻译这条（双击同样）"),
            new(new[] { "Ctrl+K", "→" }, "打开 / 关闭操作菜单：这条的全部操作、导出、清空历史（→ 要在搜索词末尾按；在「导出」上按 → 或 Enter 进去）"),
            new("←", "操作菜单开着、过滤词为空时回上一级 / 关掉它"),
            new("Shift+Tab", "在 全部 / 收藏 之间切换"),
            new("Ctrl+C", "复制译文"),
            new("Ctrl+Shift+C", "复制原文"),
            new("Ctrl+D", "收藏 / 取消收藏这条"),
            new("Ctrl+Delete", "删除（Ctrl+Z 撤销）"),
            new("Esc", "先关操作菜单，再清空搜索，最后回到浮窗"),
        }),

        // Screenshot/SelectionOverlayWindow.cs 的 OnKeyDown 和鼠标处理。
        new("screenshot", "截图 · 框选", "capture", FeatureIcons.Screenshot,
            new[]
            {
                HotKeyActions.Screenshot, HotKeyActions.ScreenshotLast, HotKeyActions.DelayedScreenshot, HotKeyActions.ScrollScreenshot,
                HotKeyActions.Ocr, HotKeyActions.PickColor,
            },
            new ShortcutEntry[]
            {
                new("Shift", "拉框时锁定成正方形（尺寸胶囊锁了比例时按那个比例）"),
                new("Alt", "拉框时从中心往外拉"),
                new("空格", "拉框时按住：整块平移"),
                new("Ctrl", "按住出十字准线"),
                new("单击", "选中鼠标下面的整个窗口（开着识别元素时是指针下那一块）"),
                // 框选时识别元素（PLAN-v20 E1）：REVIEW R97 补进速查表
                new("滚轮", "识别元素时：往上大一层、往下小一层"),
                new("Tab", "悬停时在「认元素 / 只认窗口」之间切"),
                new("双击", "没选工具时双击选区：拷贝（录屏时是开始录）"),
                new("右键", "清掉选区；没有选区时退出（画了标注时不清）"),
                new("Ctrl+单击", "选几扇窗口，松开 Ctrl 一起截（空隙是透明的）"),
                new("方向键", "移动选区 1 像素（按住 Shift 10 像素）；先点一下边或角，就只动它"),
                new("Ctrl+方向键", "把那条边往外推（按住 Shift 10 像素）"),
                new("Alt+方向键", "把那条边往里收（按住 Shift 10 像素）"),
                new(Shot("lastRegion"), "跳到上次截的区域"),
                new(Shot("pickColor"), "复制放大镜里的色值"),
                new(Shot("hideBars"), "隐藏 / 显示工具栏（按住工具栏左头的把手能拖开，双击回原位）"),
                new("Esc", "逐级退出：收下正在输入的文字、取消选中的标注、收起工具，最后退出截图"),
                new("Ctrl+W", "退出截图"),
            }, new[] { Feature.Screenshot, Feature.Translate, Feature.Recording }), // 截图翻译、录屏也用这一层框选（mac 同）
        new("screenshot", "截图 · 标注", "capture", Glyphs.Annotate, Array.Empty<string>(), ShotToolRows().Concat(new ShortcutEntry[]
        {
            new(Shot("crop"), "裁剪"),
            new("Shift", "拖的时候按住：正方形 / 正圆、线吸到 45°"),
            new("Alt", "拖的时候按住：从中心往外画"),
            new("Ctrl+=", "Ctrl+-", "选中的标注加粗 / 变细（文字是换字号）"),
            new("滚轮", "指针在选中的标注上：加粗 / 变细"),
            new("Ctrl+D", "复制一份选中的标注（按住 Alt 拖动同样）"),
            new(new[] { "←", "→", "↑", "↓" }, "挪选中的标注 1 px，Shift 10 px"),
            new("Delete", "Backspace", "删除选中的标注"),
            new(new[] { Shot("undo"), Shot("redo"), "Ctrl+Shift+Z" }, "撤销 / 重做"),
            new("Ctrl+Enter", "Esc", "文字框里收下文字（Enter 是换行；点外面也收下）"),
        }).ToArray()),
        new("screenshot", "截图 · 出图", "capture", Glyphs.Save, Array.Empty<string>(), new ShortcutEntry[]
        {
            new("Enter", Shot("copy"), "拷贝（识字 / 截图翻译时是确认，录屏时是开始录）"),
            new(Shot("save"), "存储到截图文件夹"),
            new(Shot("saveAs"), "另存为…"),
            new(Shot("pin"), "钉到屏幕"),
            new(Shot("paste"), "拷贝并贴进上次贴过的 App（第一次先选）"),
            ScrollRow("scroll", "长截图：往下滚 / 往上滚"),
            ScrollRow("autoScroll", "自动滚动长截图：往下 / 往上"),
            new(Shot("record"), "录屏（选区不变；有标注时不切）", Feature.Recording),
            new(Shot("recognize"), "识字：在图上选，没选就拷全部"),
            new(Shot("translate"), "截图翻译"),
        }),

        // ScrollingCapture.cs（长截图期间临时注册的键）、PinWindow.cs、RecordingCountdown.cs。
        new("screenshot", "长截图", "capture", Glyphs.LongScreenshot, Array.Empty<string>(), new ShortcutEntry[]
        {
            new("滚轮", "往哪边滚就往哪边接（自动滚动时不用动）"),
            new("空格", "自动滚动 / 停下"),
            new("A", "标注（在长图上画，画完再出图）"),
            new("Enter", "Ctrl+C", "拼好，拷贝"),
            new("Ctrl+S", "存储到截图文件夹"),
            new("Ctrl+Shift+S", "另存为…"),
            new("Esc", "放弃（拼长了要按两下）"),
        }),
        // 全局的三项（钉住剪贴板内容、隐藏 / 显示全部、关闭全部）不设默认键，没设时那一行写「未设置」（同 mac）。
        new("screenshot", "钉图", "capture", FeatureIcons.Pin, new[] { HotKeyActions.PinClipboard, HotKeyActions.PinsToggle, HotKeyActions.PinsClose }, new ShortcutEntry[]
        {
            new("滚轮", "缩放（10%–500%）"),
            new("触控板捏合", "缩放（两指上下滑不缩放）"),
            new("Alt+滚轮", "调透明度（10%–100%）"),
            new("Ctrl+=", "Ctrl+-", "放大 / 缩小一档"),
            new("Ctrl+0", "原始大小（滚轮、捏合、拖边拖角缩放）"),
            new("方向键", "微调位置（按住 Shift 一下 10 像素）"),
            new("Ctrl+C", "拷贝"),
            new("A", "标注，点「完成」标到钉图上"),
            new("Ctrl+S", "存储到截图文件夹"),
            new("Ctrl+Shift+S", "另存为…"),
            new("O", "识字并拷贝"),
            new(new[] { "Esc", "Ctrl+W", "双击" }, "关闭"),
        }),
        // 录屏、录音分两组（同 mac 速查表，REVIEW R97）
        new("record", "录屏", "capture", FeatureIcons.Record, new[] { HotKeyActions.Record, HotKeyActions.RecordPause }, new ShortcutEntry[]
        {
            new("Enter", "双击选区", "框好以后开始（有倒数时倒数完开始）"),
            new("Esc", "框选和倒数的时候取消"),
            // 键帽是现在设的组合（没设就空着，上面那行写着「未设置」）
            new(GlobalPresses(HotKeyActions.Record), "录着时再按一次：停止并保存（托盘菜单里的「停止录屏」、录屏控制条的 ■ 同样）"),
        }),
        new("record", "录音", "capture", FeatureIcons.RecordAudio, new[] { HotKeyActions.Audio }, new ShortcutEntry[]
        {
            new(GlobalPresses(HotKeyActions.Audio), "控制条开着、还没开始时开始录音（点控制条的 ● 同样）"),
            new(GlobalPresses(HotKeyActions.Audio), "录着时再按一次：停止并保存（托盘菜单里的「停止录音」、录音控制条的 ■ 同样）"),
        }),

        // 标注窗口（长截图按「标注」、截图历史改标注，mac 的「标注」组）：Screenshot/LongAnnotateWindow.cs。
        new("screenshot", "标注", "capture", Glyphs.Annotate, Array.Empty<string>(), new ShortcutEntry[]
        {
            // 键照截图时的键走（窗口按改过的键认，REVIEW R97：原来写死）
            ShotKeys.ToolsAreDefault(SettingsService.Current.ScreenshotKeys)
                ? new ShortcutEntry("1–0", "M", "标注工具（再按一次收起）")
                : new ShortcutEntry(Shot("rectangle"), Shot("magnifier"), "标注工具，各自的键见「截图 · 标注」（再按一次收起）"),
            new("Delete", "删除选中的标注"),
            new("Ctrl+D", "复制选中的标注"),
            new("方向键", "移动选中的标注"),
            new(new[] { Shot("undo"), Shot("redo"), "Ctrl+Shift+Z" }, "撤销 / 重做"),
            new(Shot("crop"), "裁剪"),
            new("空格", "按住拖动平移画面"),
            new("Ctrl+0", "Ctrl+1", "适配 / 原始大小"),
            new("Ctrl+=", "Ctrl+-", "放大 / 缩小"),
            new("Enter", Shot("copy"), "拷贝"),
            new(Shot("save"), "存储到截图文件夹"),
            new(Shot("saveAs"), "另存为…"),
            new(Shot("recognize"), "识字并拷贝"),
            new("Esc", "收起工具 / 退出（画过要按两下）"),
        }),

        // Screenshot/ShotHistoryWindow.cs。
        new("screenshot", "截图历史", "capture", FeatureIcons.ScreenshotHistory, new[] { HotKeyActions.ShotHistory }, new ShortcutEntry[]
        {
            new("双击", "Enter", "改标注（录制的是用默认程序打开）"),
            new("右键", "这一条的全部操作；右键点选中的那几张里的一张是整批的"),
            new("Ctrl+单击", "Shift+单击", "多选：加选或去掉 / 从上一张连过去"),
            new("Ctrl+A", "全选列出来的"),
            new("←→↑↓", "挑图（↑↓ 跳一行）；按住 Shift 连着选"),
            new("Ctrl+C", "拷贝（选着几张时拷成几个文件）"),
            new("Ctrl+S", "存储到截图文件夹"),
            new("Ctrl+Shift+S", "另存为…"),
            new("P", "钉到屏幕"),
            new("Ctrl+O", "识字并拷贝"),
            new("Ctrl+Shift+R", "在资源管理器中显示"),
            new("Ctrl+F", "跳到搜索框"),
            new("Ctrl+1–4", "全部 / 截图 / 长截图 / 录制"),
            new("Delete", "删掉选中的（Ctrl+Z 撤销）"),
            new("拖出去", "发一份到别的程序或文件夹（历史里那条还在）"),
        }),

        // 晾衣绳（PLAN-v35 D4，mac ShortcutsSheet 的「晾衣绳」组）：全局的「晾衣绳」不设默认键，没设时那一行写「未设置」。
        // 卡片上的鼠标在 Screenshot/ClotheslineCard.cs，指针停在卡上时的键在 Clothesline.TakeKeys。
        new("screenshot", "晾衣绳", "capture", FeatureIcons.Clothesline, new[] { HotKeyActions.Clothesline }, new ShortcutEntry[]
        {
            new("停在屏幕最上沿", "那一排出来（移开收起；截完图挂上去时也会自己出来）"),
            new("单击", "拷贝那一张"),
            new("双击", "改标注（录制的是打开）"),
            new("拖出去", "发一份到别的程序或文件夹（那一张还挂着）"),
            new("Ctrl+C", "Ctrl+S", "指针停在一张上时：拷贝 / 存储它"),
            new("空格", "指针停在一张上时：看大图，再按一次收回"),
            new("Backspace", "Delete", "指针停在一张上时：取下它（Ctrl+Z 挂回来）"),
            new("Esc", "指针停在一张上时：收起（大图开着时先收大图）"),
            new("✕", "取下（右键菜单里还有存储、钉图、全部存储、从历史里删掉）"),
        }),

        // 便签（PLAN-v13，照 mac 速查表的四组）：快速记一条在 Notes/NoteCaptureWindow.cs 的 OnRootKeyDown / OnBodyKeyDown；
        // 打开的便签（那叠、浮动、全部便签窗口共用）在 NoteSheetView.OnKeyDown + NoteEditor.Input.cs 的 OnPreviewKeyDown；
        // 全部便签窗口自己的在 NotesWindow.OnKeyDown。新建便签、全部便签不设默认键，没设时那两行写「未设置」。
        new("notes", "便签", "notes", FeatureIcons.Notes,
            new[] { HotKeyActions.NoteCapture, HotKeyActions.NoteNew, HotKeyActions.NoteAll, HotKeyActions.NoteDeck, HotKeyActions.NoteFromSelection },
            new ShortcutEntry[]
            {
                new("Enter", "快速记一条里：记下"),
                new("Shift+Enter", "快速记一条里：换行"),
                new("Tab", "快速记一条里：记成新便签时去填标题，再按一次（或 Enter）回到正文"),
                new("Ctrl+1", "快速记一条里：记成新便签"),
                new("Ctrl+2–9", "快速记一条里：接在最近改过的某一条便签后面"),
                new("Esc", "快速记一条里：清空并关闭（点外面、再按一次全局快捷键、Ctrl+W 也是关闭，写了一半的留着）"),
            }),
        new("notes", "便签 · 屏幕边缘", "notes", Glyphs.DockRight, Array.Empty<string>(), new ShortcutEntry[]
        {
            new("Esc", "Ctrl+W", "关掉打开的便签，那一列标签也一起收回"),
            new("Ctrl+P", "固定 / 取消固定（固定的便签点别处不收起；浮在屏幕上的便签固定后重启还回到原处）"),
            new("Ctrl+K", "操作菜单：固定、颜色、任务、归档、删除、浮在屏幕上、在「全部便签」里打开、导出为 Markdown、便签设置"),
            new("Ctrl+.", "换成下一种纸色"),
            new("Ctrl+Shift+A", "归档"),
            new("Ctrl+Shift+Delete", "删除（进「最近删除」）"),
            new("Ctrl+T", "任务：光标所在的行（选了几行就是那几行）变成任务，再按一次变回普通行；点行首的方框打勾"),
            new("Enter", "Tab", "正文里：任务行、列表行回车接着下一条，空的那条上回车退出列表；Tab / Shift+Tab 缩进、退回"),
            new("Ctrl+F", "在这条便签里查找（Esc 先关查找条，再按才关便签）"),
            new(new[] { "Ctrl+Z", "Ctrl+Y", "Ctrl+Shift+Z" }, "撤销 / 重做打的字（勾任务、回车接出来的下一条也能撤）"),
            new("Ctrl", "按住它点正文里的链接：打开（网址和邮件地址；不按 Ctrl 是放光标）"),
            new("Ctrl+B", "Ctrl+I", "正文里：粗体、斜体（选区整段一种：不全是就全加上；全都是就去掉；没选字插一对，光标在中间）"),
            new("Ctrl+Shift+X", "Ctrl+E", "正文里：删除线（同上）、代码（只在没选字时插一对；代码块里不加）"),
            new("Ctrl+V", "选中一段字时粘贴一个网址：粘成链接，字不变；剪贴板里是图片时插一张（也可以把图片文件拖进来）"),
            new("Ctrl+Alt+Shift+V", "粘贴为纯文本：网页、文稿里的格式也不转成 Markdown"),
            new("菜单键", "Shift+F10", "正文里：弹出右键菜单"),
            new(Array.Empty<string>(), "正文里右键：任务状态（五种）、文字颜色、格式、插入图片…；点在方框上只弹五种状态，点在图片上是宽度、裁切、拷贝"),
            new("Ctrl+,", "打开 设置 › 便签"),
            new("Alt", "按住它拖边上的药丸：换边、换高度"),
        }),
        new("notes", "便签 · 浮在屏幕上", "notes", Glyphs.Pin, Array.Empty<string>(), new ShortcutEntry[]
        {
            new("Esc", "Ctrl+W", "收回边缘（固定着的也收）"),
            new("Ctrl+K", "操作菜单里的「收回边缘」；别的键同屏幕边缘里打开的便签"),
            new("Ctrl+,", "打开 设置 › 便签"),
        }),
        new("notes", "便签 · 全部便签", "notes", Glyphs.Columns, Array.Empty<string>(), new ShortcutEntry[]
        {
            new("Ctrl+1", "Ctrl+2", "便签墙 / 列表（同工具栏上的切换；下次打开是上次用的那种）"),
            new("Esc", "便签墙上：收回编辑卡（点旁边变暗的地方也行）"),
            new("Ctrl+N", "新建便签（便签墙上直接打开它的编辑卡）"),
            new("Ctrl+F", "搜索便签；光标在正文里时是在这条便签里查找"),
            // 便签墙的键（PLAN-v20 N3）和墙上的删除、关窗（REVIEW R99）
            new(new[] { "←", "→", "↑", "↓" }, "便签墙上：挑卡片"),
            new("Enter", "空格", "便签墙上：放大挑中的那张来编辑"),
            new("Delete", "Backspace", "列表或便签墙上：删除选中的便签，进「最近删除」（在最近删除里是永久删除，要确认）"),
            new("Ctrl+Z", "焦点不在输入框里时：放回刚删的便签（连着删了几条就一条条放回）"),
            new("Ctrl+W", "没开编辑卡时：关掉全部便签窗口"),
            new(Array.Empty<string>(), "打开的便签里的键同「便签 · 屏幕边缘」"),
        }),

        // StatusScreen/StatusPicker.cs 的 OnKeyDown（选状态的面板）、StatusScreenHost（进入之后：Core 的 ExitHold / Passcode）。
        new("statusScreen", "状态屏", "statusScreen", FeatureIcons.StatusScreen, new[] { HotKeyActions.StatusScreen }, new ShortcutEntry[]
        {
            new("←→", "↑↓", "选状态（再按一次全局快捷键也是选下一张）"),
            new("Tab", "Shift+Tab", "选下一张 / 上一张"),
            new("1–9", "直接进入那一张"),
            new("Enter", "进入选中的状态"),
            new("Esc", "Ctrl+W", "收起选状态的面板"),
            new("Esc", "进入之后按住 2 秒：退出（设了退出密码时接着输密码）"),
            new(Array.Empty<string>(), "进入之后：动一下鼠标，再用鼠标按住屏幕底部的提示 2 秒，也能退出"),
            new(Array.Empty<string>(), "不遮屏时：用鼠标按住屏幕顶上的胶囊 2 秒，或点托盘图标"),
            new("0–9", "设了退出密码时：输密码（主键盘那一排和小键盘都行），Backspace 删一位，Esc 不输了"),
        }),

        // Launcher/LauncherModel.cs 的「提醒 …」（Core 的 ReminderPhrase / ReminderLauncher）、Reminders/ReminderScreen.cs 的全屏。
        new("reminders", "提醒", "reminders", FeatureIcons.Reminders, new[] { HotKeyActions.ReminderNew }, new ShortcutEntry[]
        {
            new("提醒 10分钟 喝水", "tx 明天9点 交周报", "启动器里一句话建一次性的提醒（也认 remind）"),
            new("Enter", "建好提醒；已有的那条是打开 / 暂停"),
            new("Ctrl+Enter", "已有的那条：到设置里编辑"),
            new("Enter", "Esc", "全屏提醒：知道了（出来后 1 秒内不算）"),
        }),

        // KeepAwake/KeepAwakeHost.cs（插件，PLAN-v20 K1）：启动器里「awake …」（Core 的 KeepAwakePlan / KeepAwakeLauncher）。
        new("keepAwake", "保持唤醒", "keepAwake", FeatureIcons.KeepAwake, new[] { HotKeyActions.KeepAwake }, new ShortcutEntry[]
        {
            new("awake 2小时", "保持唤醒 到18点", "启动器里开一段（也认「防息屏」「awake 30m」「awake 无限期」）"),
            new("Enter", "开这一段；开着时第一行是「停止保持唤醒」"),
        }),

        // AppShortcuts/（插件，PLAN-v32，mac ShortcutsSheet 的 appShortcuts 那一组）：按住的键按此刻设的写。
        new("appShortcuts", "App 快捷键", "shortcut", FeatureIcons.AppShortcuts, new[] { HotKeyActions.AppShortcuts }, new ShortcutEntry[]
        {
            new(HoldKeys.Name(AppShortcutsHost.CurrentHoldKey), "单独按住一会儿：弹出当前程序菜单里的全部快捷键，松开就收（按哪个键、按多久在设置里改）"),
            new(Array.Empty<string>(), "弹出后按着它再按别的键：这一下照常给程序，面板收起"),
            new(Array.Empty<string>(), "点一行：执行它"),
            new(Array.Empty<string>(), "点一下搜索框：留住，打字搜菜单里的名字（中文也认拼音和首字母）"),
            new("↑↓", "留住时：换选中的一行"),
            new("Enter", "留住时：执行选中的那一行"),
            new(Array.Empty<string>(), "留住时按列表里有的组合（比如 Ctrl+S）：执行那一项"),
            new("Esc", "先清空搜索，再按一次收起；点外面、切走也收起"),
        }),

        // WindowSwitcher/（插件，PLAN-v55，mac ShortcutsSheet 的「切换窗口」那一组）：面板里的键在 Core SwitcherRules.CommandFor。
        new("windowSwitcher", "窗口切换器", "windowSwitcher", FeatureIcons.DockPreview, new[]
        {
            HotKeyActions.WindowSwitcher, HotKeyActions.WindowSwitcherApp, HotKeyActions.WindowSwitcherScreen,
        }, new ShortcutEntry[]
        {
            new(Array.Empty<string>(), "按住修饰键连按往后挑，加按 Shift 往前；松开就切到选中的那扇（按一下马上松开 = 切回上一扇；设置里能改成松开后保持开着）"),
            new("←→", "↑↓", "挪选中；鼠标停在一张上也选中它，点一下切过去"),
            new("Enter", "空格", "切到选中的那扇（鼠标按键打开的没有要松开的键，用它）"),
            new("W", "关掉选中的窗口"),
            new("M", "最小化选中的窗口"),
            new("Q", "关掉选中窗口那个程序的全部窗口"),
            new("H", "最小化选中窗口那个程序的全部窗口，再按一下还原"),
            new("F", "切过去并最大化，已经最大化的还原"),
            new("1–9", "直接切到第几张"),
            new("/", "打字搜索窗口和程序（中文可以打拼音），Enter 切过去，Esc 清掉搜索"),
            new("`", "↓", "图标样式里同一个程序合成一格时：在它的窗口里挑"),
            new(Array.Empty<string>(), "滚轮上下翻排；悬停缩略图时角上能关闭、最小化、最大化，中键点一下也能关掉"),
            new("Esc", "不切了，收起"),
        }),

        // WindowLayout/（插件，PLAN-v55，mac ShortcutsSheet 的 windowLayout 那一组）：十九个全局键和两句说明。
        new("windowLayout", "窗口布局", "windowLayout", WindowLayoutGlyphs.Plugin, WindowLayoutActions.Ids, new ShortcutEntry[]
        {
            new(Array.Empty<string>(), "摆的是前台程序当前的窗口，避开任务栏；「还原窗口」回到第一次摆之前的样子"),
            new(Array.Empty<string>(), "启动器里打「左半」「最大化」「居中」也能摆"),
        }),

        // Shell/NoticeNotch.cs、NoticeBoard.cs（插件，PLAN-v61，mac ShortcutsSheet 的刘海岛那一组）；一直列：没添加插件时只剩说提示的那一行（Shell/Notice.cs）
        new("island", "刘海岛", "island", FeatureIcons.Island, new[] { HotKeyActions.Island }, new ShortcutEntry[]
        {
            new(Array.Empty<string>(), "点刘海或在刘海上两指往下滑：打开——刘海两边挂着东西时是它的卡片，再往下滑一次轮到下一个，最后是快捷动作", Feature.Island),
            new(Array.Empty<string>(), "两指往上推：收起；正在放歌时左右滑切歌", Feature.Island),
            new(Array.Empty<string>(), "把文件拖到刘海上暂存", Feature.Island),
            new("←→", "Enter", "用快捷键打开时：选快捷动作、执行", Feature.Island),
            new("Esc", "收起", Feature.Island),
            new(Array.Empty<string>(), "鼠标挪到弹出的提示上：停住、展开看全文和按钮；在岛上双指往上滑收起"),
        }, Always: true),

        // Shell/HomePanel.cs（PLAN-v10 §5）：托盘左键打开；全局的「打开主界面」不设默认键。
        new("general", "主界面", "general", FeatureIcons.Home, new[] { HotKeyActions.Home }, new ShortcutEntry[]
        {
            new("←→↑↓", "Tab", "选一格（左右到头绕回）"),
            new("Enter", "空格", "执行选中的那一格"),
            new("Ctrl+,", "打开设置"),
            new("Ctrl+Q", "退出 Kitty Tools"),
            new("Esc", "Ctrl+W", "收起"),
        }),

        // Settings/SettingsWindow.cs 的 OnRecordKeyDown（只在录快捷键时）。
        new("general", "设置窗", "general", FeatureIcons.General, Array.Empty<string>(), new ShortcutEntry[]
        {
            new("Alt+←", "从详情页、推进去的那一页返回（键盘的后退键、鼠标侧键同样）"),
            new("Esc", "录快捷键时取消；按下带 Ctrl / Alt / Shift / Win 的组合就存成新的"),
        }),
    };
}
