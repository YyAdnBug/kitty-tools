// 设置 › 通用 › 托盘（PLAN-v29 M1 M2、PLAN-v54，照 mac Settings/MenuBarPage.swift）：mac 叫「菜单栏」，Windows 对应的是托盘
// （mac 第一行「在菜单栏显示图标」没有：托盘图标由系统 设置 › 个性化 › 任务栏 管，程序藏不了自己的）。从上到下：
// ① 托盘图标：图标样式（单色剪影 / 彩色，两张缩略图）；② 主界面：左键点图标（打开主界面 / 弹出菜单，两张缩略图）、按功能分组；
// ③ 常用（主界面最上面一排、托盘右键菜单第一组，最多 5 个）和其余几组，一组一个有序列表（PLAN-v23 L1：拖动、Alt + ↑↓、右键上移 / 下移）。
//    一行：图钉放进 / 移出常用（满了别的行灰着），开关 = 主界面上显示不显示（常用里的没有：要藏先移出去）；功能关着、插件没添加的
//    灰着、行尾「打开…」/「添加…」（和藏分开，mac A8）。挪一组只换这一组在整片先后里的位置（HomeLayout.Reordered）。
//    放上来的启动器命令在「命令」那一组（开关关掉 = 拿掉）；
// ④ 最下面单独一组「添加命令…」（一个菜单，按命令表的四组分节平铺）列出还没放的。
// 最后一行「恢复默认」是子页通用的那个（Subpages.cs；放上来的命令不归它管，同 mac；底部提示带「撤销」）。
using KittyTools.Core;
using KittyTools.Core.Sync;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    /// <summary>通用页「托盘 ›」那一行（插件下面，mac 通用页第一组「菜单栏 ›」的位置）：行尾写主界面藏了几个。</summary>
    private void AddHomeRow()
        => AddSubpageRow(T("托盘"), string.Empty, () => OpenSubpage("general", "home"),
            new SettingsSummary.RowValue(HomeLayout.Summary(SettingsService.Current.HomeHidden, HomeTiles.Catalog().Select(tile => tile.Id))));

    private void BuildGeneralHome()
    {
        var settings = SettingsService.Current;
        var catalog = HomeTiles.Catalog();
        var layout = HomeTiles.Arrangement();
        AddSubpageHeader("general", "home", HomeLayout.Summary(settings.HomeHidden, catalog.Select(tile => tile.Id)));

        _content.Children.Add(SettingsUi.Section(T("托盘图标")));
        var sketches = new List<Border>();
        // 换了当场变（SettingsService.Changed → Tray.Refresh），下面「左键点图标」那两张里的图标跟着换
        Anchor("general.iconStyle", AddCard(Thumbnails.Row(T("图标样式"),
            index => index == 1 ? T("App 图标的样子，颜色不变") : T("灰色剪影，跟着任务栏深浅变色"), null,
            new[] { T("单色"), T("彩色") }, index => IconStyleThumbnail(color: index == 1), settings.StatusItemStyle == "color" ? 1 : 0,
            index =>
            {
                SaveTray(() => settings.StatusItemStyle = index == 1 ? "color" : "template");
                foreach (var sketch in sketches)
                {
                    sketch.Child = TrayIconSketch(index == 1, 11, TaskbarInk());
                }
            })));

        _content.Children.Add(SettingsUi.Section(T("主界面")));
        // 两种结果做成两项的选单，看一眼就知道有另一种（mac 2026-12-19：有人把格子一个个全关了、左键还开出空面板，问要「一键关闭」）
        Anchor("general.homeClick", AddCard(Thumbnails.Row(T("左键点图标"),
            index => index == 1 ? T("和右键一样，主界面用快捷键打开") : T("右键弹菜单"),
            T("选「弹出菜单」后，左键和右键一样弹菜单；主界面还能用快捷键「打开主界面」、在启动器里或再打开一次 Kitty Tools 打开。主界面里一格都没有时，左键也弹菜单。"),
            new[] { T("打开主界面"), T("弹出菜单") }, index => LeftClickThumbnail(opensHome: index == 0, sketches), settings.HomeOnLeftClick ? 0 : 1,
            index => SaveTray(() => settings.HomeOnLeftClick = index == 0))));
        Anchor("general.homeGrouped", AddToggle(T("按功能分组"), string.Empty, settings.HomeGrouped, isOn =>
        {
            settings.HomeGrouped = isOn;
            SettingsService.Save();
            // 下面的列表跟着换成一组一组 / 一整片（等开关动画走完再重建）
            DispatcherQueue.TryEnqueue(() => RebuildIfShowing("general", "home"));
        }));

        var full = HomeLayout.FavoritesFull(layout.Favorites, HomeTiles.IsOn);
        var groups = HomeLayout.Arranged(catalog, layout, keepsHidden: true);
        for (var index = 0; index < groups.Count; index++)
        {
            var group = groups[index];
            // 一节的标题：常用、组名；不分组时是「其他」
            var title = group.IsFavorites ? L10n.Id("home.favorites", "常用") : group.Title.Length == 0 ? T("其他") : group.Title;
            if (index == 0)
            {
                // 第一节（没有常用时是下一组）的标题后面挂说明
                _content.Children.Add(Anchor("general.homeTiles", (FrameworkElement)SettingsUi.Section(title, null,
                    T("常用是主界面最上面的一排，最多 5 个，托盘的右键菜单里也是它们。拖动、Alt + 上下箭头或右键调整先后，点图钉放进来或移出去。开关关掉的只是主界面上不显示，快捷键、托盘菜单和启动器里照旧有。"))));
            }
            else
            {
                _content.Children.Add(SettingsUi.Section(title));
            }

            void Moved(IReadOnlyList<int> order) => SaveHomeOrder(catalog, group.IsFavorites, order.Select(position => group.Tiles[position].Id).ToList());
            var rows = group.Tiles.Select((tile, position) => HomeTileRow(tile, position, group.Tiles.Count, group.IsFavorites, full, Moved)).ToList();
            _content.Children.Add(ReorderableList(rows, title, Moved));
        }

        // 「添加命令…」单独一组里的一行（mac Section { addCommandMenu }）
        _content.Children.Add(new Border { Height = 8 });
        _content.Children.Add(SettingsUi.Row(AddCommandButton(HomeLayout.PinnedCommands(settings.HomeCommands).ToHashSet(StringComparer.Ordinal))));
    }

    /// <summary>上面两行缩略图：存下来，把最后一行「恢复默认」跟上（不重建整页，缩略图的选中圈才淡得进来）。</summary>
    private void SaveTray(Action change)
    {
        change();
        SettingsService.Save();
        RefreshHomeReset();
    }

    /// <summary>
    /// 存挪完的先后（mac MenuBarPage.save）：常用存它自己的（这一版不认识的不在列表里，丢掉）；别的组只把这一组填回不分组时的位置，
    /// 原来存着、这一版不认识的接在后面。
    /// </summary>
    private void SaveHomeOrder(IReadOnlyList<HomeTile> catalog, bool favorites, IReadOnlyList<string> changed)
    {
        var settings = SettingsService.Current;
        if (favorites)
        {
            settings.HomeFavorites = string.Join("\n", changed);
        }
        else
        {
            settings.HomeOrder = HomeLayout.Reordered(catalog, HomeTiles.Arrangement(), changed);
        }

        SettingsService.Save();
        BuildPage("general");
    }

    /// <summary>
    /// 一行（mac TileRow）：色块、名字（功能关着时下面一行说明）、图钉、开关（常用里的没有；关着的功能换成「打开…」、没添加的插件换成
    /// 「添加…」）；右键上移 / 下移，键盘 Alt + ↑↓（有序列表）。放上来的命令开关一直是开的，关掉 = 拿掉（mac shows）。
    /// </summary>
    private Border HomeTileRow(HomeTile tile, int position, int count, bool favorite, bool full, Action<IReadOnlyList<int>> moved)
    {
        var settings = SettingsService.Current;
        var command = tile.Group == HomeLayout.CommandsGroup;
        var feature = command ? (Feature?)null : Features.ForHotKey(tile.Id);
        var active = feature is not { } owner || Features.IsOn(owner);
        var control = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center };
        var subtitle = string.Empty;
        if (HomeLayout.CanFavorite(tile.Id) && (active || favorite))
        {
            control.Children.Add(PinButton(tile, favorite, full));
        }

        if (active && !favorite)
        {
            var shown = command || !HomeLayout.Ids(settings.HomeHidden).Contains(tile.Id);
            control.Children.Add(SettingsUi.Toggle(shown, isOn =>
            {
                if (command)
                {
                    if (!isOn)
                    {
                        settings.HomeCommands = HomeLayout.SetPinned(settings.HomeCommands, tile.Id, false);
                        SettingsService.Save();
                        DispatcherQueue.TryEnqueue(() => RebuildIfShowing("general", "home"));
                    }

                    return;
                }

                var hidden = HomeLayout.Ids(settings.HomeHidden).ToHashSet(StringComparer.Ordinal);
                settings.HomeHidden = HomeLayout.HiddenText(HomeLayout.Hiding(hidden, tile.Id, !isOn));
                SettingsService.Save();
                // 不整页重建（整页的开关都会闪，2026-10-29 用户反馈）：只把最后一行「恢复默认」跟上
                RefreshHomeReset();
            }, T("在主界面显示「{0}」", tile.Title)));
        }
        else if (!active)
        {
            var off = feature!.Value;
            var plugin = Features.IsPlugin(off);
            var name = Features.Title(off);
            subtitle = plugin ? T("「{0}」插件没添加", name) : T("「{0}」功能关着", name);
            // 功能叫「打开」，插件叫「添加」（同插件页的说法）；读屏带上是哪一个
            var open = new HyperlinkButton { Content = plugin ? T("添加…") : T("打开…"), Padding = new Thickness(0), VerticalAlignment = VerticalAlignment.Center };
            AutomationProperties.SetName(open, plugin ? T("添加「{0}」插件", name) : T("打开「{0}」功能", name));
            open.Click += (_, _) =>
            {
                if (plugin)
                {
                    BuildPage("plugins");
                }
                else
                {
                    OpenFeaturesPage(true);
                }
            };
            control.Children.Add(open);
        }

        var leading = KindTile.Create(tile.Family, tile.Glyph, 24);
        if (!active)
        {
            leading.Opacity = SettingsUi.DisabledOpacity;
        }

        var card = SettingsUi.Card(tile.Title, subtitle, control, leading: leading);
        AutomationProperties.SetHelpText(card, T("拖动或 Alt + 上下箭头排序；右键有上移、下移"));
        var menu = new MenuFlyout();

        void Add(string text, bool enabled, int offset)
        {
            var order = Enumerable.Range(0, count).ToList();
            if (enabled)
            {
                (order[position], order[position + offset]) = (order[position + offset], order[position]);
            }

            void Run() => moved(order);
            var item = new MenuFlyoutItem { Text = text, IsEnabled = enabled };
            item.Click += (_, _) => Run();
            menu.Items.Add(item);
            // 列表里键盘也能用（PLAN-v23 L1）：Alt + ↑ / ↓ 挪，同右键菜单
            SettingsUi.RememberAction(card, text, enabled, Run);
        }

        Add(T("上移"), position > 0, -1);
        Add(T("下移"), position < count - 1, 1);
        card.ContextFlyout = menu;
        return card;
    }

    /// <summary>
    /// 图钉（mac TileRow.pin，24 × 24）：实心 = 在常用里，点了移出去；空心 = 放进常用，满了时灰着、悬停说为什么。停用的按钮自己不出悬停提示，
    /// 所以提示挂在外面那一层。
    /// </summary>
    private Grid PinButton(HomeTile tile, bool favorite, bool full)
    {
        var button = new Button
        {
            Width = 24,
            Height = 24,
            Padding = new Thickness(0),
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(4),
            IsEnabled = favorite || !full,
            Content = new FontIcon
            {
                Glyph = favorite ? Glyphs.Pinned : Glyphs.Pin,
                FontSize = 14,
                Foreground = favorite ? new SolidColorBrush(Theme.AccentTextColor) : Theme.SecondaryText(),
            },
        };
        SettingsUi.Plain(button);
        // 字形自己带着颜色，停用时不会跟着按钮变淡
        button.Opacity = button.IsEnabled ? 1 : SettingsUi.DisabledOpacity;
        AutomationProperties.SetName(button, favorite ? T("把「{0}」移出常用", tile.Title) : T("把「{0}」放进常用", tile.Title));
        button.Click += (_, _) =>
        {
            HomeTiles.SetFavorite(tile.Id, !favorite);
            DispatcherQueue.TryEnqueue(() => RebuildIfShowing("general", "home"));
        };
        var holder = new Grid { Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent), Children = { button } };
        ToolTipService.SetToolTip(holder, favorite ? T("移出常用") : full ? T("常用最多 5 个，先移出一个") : T("放进常用"));
        return holder;
    }

    // ---- 两行缩略图（72 × 46 的小桌面；mac 的菜单栏在顶上，这里是底边的任务栏，面板、菜单从它上面出来）

    /// <summary>图标样式（mac StatusIconThumbnail）：放大的一截任务栏，靠右是图标和旁边两个别人的。</summary>
    private FrameworkElement IconStyleThumbnail(bool color)
    {
        const double bar = 22;
        var desk = Thumbnails.Desk(taskbar: bar);
        var ink = TaskbarInk();
        // 靠右 6：两个别人的 11 见方，隔 7，左边是我们的（22 宽）
        for (var index = 1; index <= 2; index++)
        {
            Thumbnails.Place(desk, new Microsoft.UI.Xaml.Shapes.Rectangle
            {
                Width = 11, Height = 11, RadiusX = 2, RadiusY = 2, Fill = new SolidColorBrush(ink), Opacity = 0.55,
            }, Thumbnails.Width - 6 - index * 11 - (index - 1) * 7, Thumbnails.Height - (bar + 11) / 2);
        }

        Thumbnails.Place(desk, TrayIconSketch(color, 22, ink), Thumbnails.Width - 6 - 2 * (11 + 7) - 22, Thumbnails.Height - bar);
        return desk;
    }

    /// <summary>左键点图标（mac LeftClickThumbnail）：图标点开着（垫一块浅底），上面是主界面（一排常用、两组小字）/ 菜单（几道字）。</summary>
    /// <param name="icons">图标那一小块记进来：换了图标样式，这一行的图标跟着换。</param>
    private FrameworkElement LeftClickThumbnail(bool opensHome, List<Border> icons)
    {
        var desk = Thumbnails.Desk(taskbar: 11);
        var ink = TaskbarInk();
        var icon = new Border
        {
            Width = 14,
            Height = 10,
            CornerRadius = new CornerRadius(2),
            Background = new SolidColorBrush(Windows.UI.Color.FromArgb(41, ink.R, ink.G, ink.B)),
            Child = TrayIconSketch(SettingsService.Current.StatusItemStyle == "color", 11, ink),
        };
        icons.Add(icon);
        Thumbnails.Place(desk, icon, 44, Thumbnails.Height - 10.5);
        var gray = new SolidColorBrush(Windows.UI.Color.FromArgb(71, 0, 0, 0));
        if (!opensHome)
        {
            Thumbnails.Place(desk, Thumbnails.ShadowBlock(24, 26.5, 3), 39, 6);
            var y = 10.0;
            foreach (var width in new[] { 14.0, 10, 15, 9 })
            {
                Thumbnails.Place(desk, new Microsoft.UI.Xaml.Shapes.Rectangle { Width = width, Height = 2, RadiusX = 1, RadiusY = 1, Fill = gray }, 43, y);
                y += 5.5;
            }

            return desk;
        }

        Thumbnails.Place(desk, Thumbnails.ShadowBlock(32, 20, 3), 32, 12.5);
        var favorites = new[] { Theme.Family.Text, Theme.Family.Text, Theme.Family.Capture, Theme.Family.Notes };
        for (var index = 0; index < favorites.Length; index++)
        {
            Thumbnails.Place(desk, new Microsoft.UI.Xaml.Shapes.Rectangle { Width = 5, Height = 5, RadiusX = 1, RadiusY = 1, Fill = new SolidColorBrush(favorites[index]) },
                35 + index * 7, 15.5);
        }

        var line = 23.0;
        foreach (var (family, width) in new[] { (Theme.Family.Text, 16.0), (Theme.Family.Capture, 20.0) })
        {
            Thumbnails.Place(desk, new Microsoft.UI.Xaml.Shapes.Rectangle { Width = 2, Height = 2, Fill = new SolidColorBrush(family) }, 35, line);
            Thumbnails.Place(desk, new Microsoft.UI.Xaml.Shapes.Rectangle { Width = width, Height = 2, RadiusX = 1, RadiusY = 1, Fill = gray }, 39, line);
            line += 4.5;
        }

        return desk;
    }

    /// <summary>缩略图里任务栏上的字色：小桌面跟着应用的深浅画，不看真的任务栏。</summary>
    private static Windows.UI.Color TaskbarInk() => Theme.EffectiveTheme == ElementTheme.Dark ? Microsoft.UI.Colors.White : Microsoft.UI.Colors.Black;

    /// <summary>托盘图标的样子（宽 size 的一格）：单色剪影 22 × 16，或者 16 见方的应用图标（mac 两种图的大小）。</summary>
    private Grid TrayIconSketch(bool color, double size, Windows.UI.Color ink)
    {
        FrameworkElement icon = color ? AppIconImage(size * 16 / 22) : TrayGlyph.Element(size, ink);
        icon.HorizontalAlignment = HorizontalAlignment.Center;
        icon.VerticalAlignment = VerticalAlignment.Center;
        return new Grid { Width = size, Height = size, Children = { icon } };
    }

    /// <summary>
    /// 「添加命令…」（mac addCommandMenu）：命令表的四组（我的脚本、自带脚本、关键词命令、系统命令）在一个菜单里分节平铺（mac Menu 里的 Section；
    /// WinUI 的 MenuFlyout 没有分节标题，用一行不能点的小字代替，同翻译服务的「+」菜单），已经放了的不列；选了接在「命令」那一节最后。
    /// </summary>
    private FrameworkElement AddCommandButton(IReadOnlySet<string> pinned)
    {
        var add = new DropDownButton { Content = T("添加命令…") };
        var flyout = new MenuFlyout { Placement = FlyoutPlacementMode.BottomEdgeAlignedLeft };
        var groups = new (string Title, IEnumerable<LauncherBuiltIn> Rows)[]
        {
            (T("我的脚本"), LauncherCommandKeys.ScriptRows),
            (T("自带脚本"), LauncherCommandKeys.BundledRows),
            (T("关键词命令"), LauncherCommandTable.BuiltIns),
            (T("系统命令"), SystemCommands.Rows()),
        };
        foreach (var (title, rows) in groups)
        {
            // 每组按名字排，和命令表一样
            var members = rows.Where(row => !pinned.Contains(row.Id)).OrderBy(CommandTitle, StringComparer.CurrentCulture).ToList();
            if (members.Count == 0)
            {
                continue;
            }

            if (flyout.Items.Count > 0)
            {
                flyout.Items.Add(new MenuFlyoutSeparator());
            }

            flyout.Items.Add(new MenuFlyoutItem { Text = title, IsEnabled = false, FontSize = Theme.Size.Caption });
            foreach (var row in members)
            {
                var item = new MenuFlyoutItem { Text = CommandTitle(row) }; // 关键词 / 系统命令显示时翻，脚本原样（PLAN-v37）
                item.Click += (_, _) =>
                {
                    var settings = SettingsService.Current;
                    settings.HomeCommands = HomeLayout.SetPinned(settings.HomeCommands, row.Id, true);
                    SettingsService.Save();
                    RebuildIfShowing("general", "home");
                };
                flyout.Items.Add(item);
            }
        }

        add.Flyout = flyout;
        add.IsEnabled = flyout.Items.Count > 0;
        AutomationProperties.SetHelpText(add, T("启动器里的命令放到主界面，点格子就在启动器里执行它；「查看端口占用」「IP 地址」在主界面里原地展开"));
        add.HorizontalAlignment = HorizontalAlignment.Left;
        return add;
    }

    /// <summary>开关拨完不整页重建：最后一行「恢复默认」（Subpages.cs 建的）原地跟上改没改过。</summary>
    private void RefreshHomeReset()
    {
        if (_content.Children.Count > 0 && _content.Children[_content.Children.Count - 1] is Button { Content: string text } reset &&
            text == L10n.Id("settings.restoreDefaults", "恢复默认")) // 同一次运行里和 Subpages.cs 建它时取的同一个字
        {
            var settings = SettingsService.Current;
            reset.IsEnabled = SettingsReset.Changed(ResettableKeys("general", "home"),
                key => SettingsSyncFields.ReadField(settings, key), SettingsSyncFields.DefaultField).Count > 0;
        }
    }
}
