// 设置 › 通用 › 主界面（PLAN-v29 M1 M2，照 mac Settings/MenuBarPage.swift ab0614f7 442973a1 1a197929）：mac 在 通用 › 菜单栏，
// Windows 没有菜单栏那一组，放成通用页「主界面 ›」一个子页（PLAN-v29 §5 第 2 条，PLAN-v28 的子页写法）；mac 那一页上面的「菜单栏图标」
// 两行 Windows 没有（托盘图标由系统管）。
// 按功能分组（「主界面的图标」单色 / 彩色 2026-12-11 删了，同 mac d59f21eb「设置里的单色图标删除」：主界面一律家族色色块）；主界面里的格子：一节一个有序列表（PLAN-v23 L1：拖动、Alt + ↑↓、右键上移 / 下移），
// 一格一个开关 = 显示不显示；功能关着、插件没添加的那几格灰着、行尾「打开…」/「添加…」（和藏分开，mac A8）。分组时挪一节只换这一节在整片
// 先后里的位置（HomeLayout.Reordered），不冲掉不分组时排好的跨节先后。放上来的启动器命令单独一节「命令」（开关关掉 = 拿掉），
// 最下面单独一组「添加命令…」（mac MenuBarPage：一个菜单，按命令表的四组分节平铺）列出还没放的。最后一行「恢复默认」是子页通用的那个
// （Subpages.cs，登记的三个键：放上来的命令不归它管，同 mac；底部提示带「撤销」）。
using KittyTools.Core;
using KittyTools.Core.Sync;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    /// <summary>通用页「主界面 ›」那一行（插件下面，mac 通用页第一组「菜单栏 ›」的位置）：行尾写藏了几格。</summary>
    private void AddHomeRow()
        => AddSubpageRow(T("主界面"), string.Empty, () => OpenSubpage("general", "home"),
            new SettingsSummary.RowValue(HomeLayout.Summary(SettingsService.Current.HomeHidden, CatalogIds(HomeTiles.Catalog()))));

    private static IEnumerable<string> CatalogIds(IEnumerable<HomeSection> catalog) => catalog.SelectMany(group => group.Tiles).Select(tile => tile.Id);

    private void BuildGeneralHome()
    {
        var settings = SettingsService.Current;
        var catalog = HomeTiles.Catalog();
        var layout = HomeArrangement.Parse(settings.HomeOrder, settings.HomeHidden, settings.HomeGrouped, settings.HomeIconStyle);
        AddSubpageHeader("general", "home", HomeLayout.Summary(settings.HomeHidden, CatalogIds(catalog)));

        // 组标题「主界面」+ 一行开关（mac MenuBarPage Section("主界面")；没有副标题）
        _content.Children.Add(SettingsUi.Section(T("主界面")));
        Anchor("general.homeGrouped", AddToggle(T("按功能分组"), string.Empty, settings.HomeGrouped, isOn =>
        {
            settings.HomeGrouped = isOn;
            SettingsService.Save();
            // 下面的列表跟着换成一节一节 / 一整片（等开关动画走完再重建）
            DispatcherQueue.TryEnqueue(() => RebuildIfShowing("general", "home"));
        }));

        var pinned = HomeLayout.PinnedCommands(settings.HomeCommands).ToHashSet(StringComparer.Ordinal);
        var groups = HomeLayout.Ordered(catalog, layout.Order, layout.Grouped);
        for (var index = 0; index < groups.Count; index++)
        {
            var tiles = groups[index].Tiles;
            if (tiles.Count == 0)
            {
                continue;
            }

            var title = layout.Grouped ? groups[index].Title ?? string.Empty : T("主界面里的格子");
            if (index == 0)
            {
                // 第一节的标题后面挂说明（mac InfoButton）；分组时标题是那一节的名字，不分组时是「主界面里的格子」
                _content.Children.Add(Anchor("general.homeTiles", (FrameworkElement)SettingsUi.Section(title, null,
                    T("关掉的只是主界面上不显示，快捷键、托盘菜单和启动器里照旧有。拖动、Alt + 上下箭头或右键调整先后；不分组时整片一起排。放上来的命令关掉就是拿掉。"))));
            }
            else
            {
                _content.Children.Add(SettingsUi.Section(title));
            }

            void Moved(IReadOnlyList<int> order) => SaveHomeOrder(catalog, order.Select(position => tiles[position].Id).ToList());
            var rows = tiles.Select((tile, position) => HomeTileRow(tile, position, tiles.Count, pinned.Contains(tile.Id), Moved)).ToList();
            _content.Children.Add(ReorderableList(rows, T("主界面里的格子：{0}", title), Moved));
        }

        // 「添加命令…」单独一组里的一行（mac Section { addCommandMenu }）
        _content.Children.Add(new Border { Height = 8 });
        _content.Children.Add(SettingsUi.Row(AddCommandButton(pinned)));
    }

    /// <summary>存挪完的先后（mac MenuBarPage.save）：分组时只把这一节填回不分组时的位置；原来存着、这一版不认识的接在后面。</summary>
    private void SaveHomeOrder(IReadOnlyList<HomeSection> catalog, IReadOnlyList<string> changed)
    {
        var settings = SettingsService.Current;
        var layout = HomeArrangement.Parse(settings.HomeOrder, settings.HomeHidden, settings.HomeGrouped, settings.HomeIconStyle);
        settings.HomeOrder = HomeLayout.Reordered(catalog, layout, changed);
        SettingsService.Save();
        BuildPage("general");
    }

    /// <summary>
    /// 一行：色块、名字（功能关着时下面一行说明）、开关（关着的功能换成「打开…」、没添加的插件换成「添加…」）；右键上移 / 下移，
    /// 键盘 Alt + ↑↓（有序列表）。放上来的命令开关一直是开的，关掉 = 拿掉（mac shows）。
    /// </summary>
    private Border HomeTileRow(HomeTile tile, int position, int count, bool command, Action<IReadOnlyList<int>> moved)
    {
        var settings = SettingsService.Current;
        var feature = command ? (Feature?)null : Features.ForHotKey(tile.Id);
        var active = feature is not { } owner || Features.IsOn(owner);
        FrameworkElement control;
        var subtitle = string.Empty;
        if (active)
        {
            var shown = command || !HomeLayout.Ids(settings.HomeHidden).Contains(tile.Id);
            control = SettingsUi.Toggle(shown, isOn =>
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
            }, T("在主界面显示「{0}」", tile.Title));
        }
        else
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
            control = open;
        }

        var leading = KindTile.Create(tile.Family, tile.Glyph, 24);
        if (!active)
        {
            leading.Opacity = 0.55;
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
            var members = rows.Where(row => !pinned.Contains(row.Id)).ToList();
            if (members.Count == 0)
            {
                continue;
            }

            if (flyout.Items.Count > 0)
            {
                flyout.Items.Add(new MenuFlyoutSeparator());
            }

            flyout.Items.Add(new MenuFlyoutItem { Text = title, IsEnabled = false, FontSize = 12 });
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
