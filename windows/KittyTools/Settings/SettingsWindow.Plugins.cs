// 设置 › 插件（PLAN-v28 D2；PLAN-v44 复查照 mac Settings/PluginsPage.swift、PluginIntroPage.swift、PluginSections.swift 重画）：
// - 插件页：「已添加」一节在最上面，没添加的按用途分组（Core PluginCatalog.Sections，空节不画）。一行 = 28 色块 + 名字（+「新」、缺授权时橙字
//   「要授权」）+ 一句（一行截断）+ 没添加的品牌粉「添加」+ ›；点没添加的推进介绍页、点添加了的换到它的设置页（侧栏亮「插件」，‹ 回这一页）。
//   行上不再有「移除」（在各插件页底「关于这个插件」里）。页底两行推进行「功能」「脚本命令」，最后一句页脚。
// - 介绍页（详情页 _detail = ("plugins", 键)，‹ / Alt + ← 回插件页；PLAN-v54 照 mac 0.12.0 重排，看图就懂的不用读）：一张图（PluginPicture）+ 添加那一行、
//   最多三句话（能做什么两条、怎么用一句）+ 设了键的全局动作（最多 4 个）、要的授权、折着的「更多」（剩下的一条、剩下的动作、后台、同步）。
//   启动器「添加…插件」带到这里（mac showPlugin：不直接添加，先看清能做什么）。
// - 各插件页底「关于这个插件」（AddPluginAbout）：后台、同步、「X插件」+「移除」。移除了回插件页、描出那一行两秒。
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Windows.Devices.Radios;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    /// <summary>插件的页左上角的 ‹ 回插件页（mac 工具栏的「‹」，读屏名同 mac「插件」）。</summary>
    private void SetPluginBack() => SetBack(T("插件"), T("插件"), () => BuildPage("plugins"));

    /// <summary>插件页（全部插件）；_detail 是 ("plugins", 键) 时是那个插件的介绍页。</summary>
    private void BuildPluginsPage()
    {
        if (_detail is { Page: "plugins" } open)
        {
            if (Features.ForPage(open.Id) is { } shown && Features.IsPlugin(shown) && Features.IsAvailable(shown))
            {
                BuildPluginIntro(shown);
                return;
            }

            _detail = null;
        }

        var plugins = Features.Plugins.Select(Features.Key).ToList();
        var added = Features.Plugins.Where(Features.IsOn).Select(Features.Key).ToHashSet();
        // 页头那一句：添加了几个（mac PluginsPage）
        AddHeader(PageHeader("plugins", T("添加了 {0} 个，共 {1} 个", added.Count, plugins.Count)));
        foreach (var section in PluginCatalog.Sections(plugins, added))
        {
            _content.Children.Add(SettingsUi.Section(T(section.Title)));
            foreach (var key in section.Plugins)
            {
                if (Features.ForPage(key) is { } plugin)
                {
                    _content.Children.Add(PluginRow(plugin, added.Contains(key)));
                }
            }
        }

        // 页底两行（mac PluginsPage）：功能的开关在哪、自己写小命令的脚本命令（换到启动器页，mac D2）；页脚在它们下面
        _content.Children.Add(new Border { Height = 8 });
        _content.Children.Add(SettingsUi.PushRow(T("功能"), T("剪贴板、启动器、翻译、截图、录制的开关"), null, false, () => OpenFeaturesPage(true),
            leading: PushTile("general", "")));
        _content.Children.Add(SettingsUi.PushRow(T("脚本命令"), T("想自己写个小命令，在启动器里跑"), null, false, () => OpenLauncherSubpage(null),
            leading: PushTile("launcher", Glyphs.CommandPrompt)));
        _content.Children.Add(SettingsUi.Footnote(
            T("新装时插件都没添加。添加了才出现在托盘、主界面、快捷键和启动器里，设置在这一页点进去；移除了设置和数据都留着，再添加就回来。")));
    }

    /// <summary>
    /// 插件页的一行（mac PluginRow）：色块、名字（新 / 要授权）、一句话是一颗按钮（键盘、读屏都能用）；没添加时旁边一颗品牌粉「添加」（兄弟控件，
    /// 不并进那颗按钮）；最后一个 ›（点它同点这一行）。行在分组框里（SettingsUi.Row），Tag 是 plugin:键（移除后描它）。
    /// </summary>
    private Border PluginRow(Feature plugin, bool added)
    {
        var key = Features.Key(plugin);
        var title = Features.Title(plugin);

        void Open()
        {
            if (added)
            {
                BuildPage(key);
            }
            else
            {
                OpenDetail("plugins", key);
            }
        }

        var name = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6 };
        name.Children.Add(new TextBlock { Text = title, VerticalAlignment = VerticalAlignment.Center });
        if (WhatsNew.Marks(key, _whatsNewShown))
        {
            var tag = SettingsUi.NewTag();
            tag.VerticalAlignment = VerticalAlignment.Center;
            name.Children.Add(tag);
        }

        var lacks = added && LacksAccess(plugin);
        if (lacks)
        {
            name.Children.Add(new TextBlock
            {
                Text = T("要授权"),
                FontSize = Theme.FontSize("Kitty.FontSize.Label"),
                Foreground = Theme.Caution(),
                VerticalAlignment = VerticalAlignment.Center,
            });
        }

        var texts = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center };
        texts.Children.Add(name);
        texts.Children.Add(new TextBlock
        {
            Text = Features.Blurb(plugin),
            FontSize = Theme.FontSize("Kitty.FontSize.Label"),
            Foreground = Theme.SecondaryText(),
            MaxLines = 1,
            TextTrimming = TextTrimming.CharacterEllipsis,
        });
        var tile = KindTile.Create(FamilyForPage(key), Pages.First(entry => entry.Tag == key).Glyph, 28);
        tile.VerticalAlignment = VerticalAlignment.Center;
        var line = new Grid { ColumnSpacing = 10 };
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        line.Children.Add(tile);
        Grid.SetColumn(texts, 1);
        line.Children.Add(texts);
        var open = new Button
        {
            Content = line,
            Padding = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            BorderThickness = new Thickness(0),
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
        };
        // 同推进行：指上去不铺底，按下去字淡一下（按钮自己的）
        SettingsUi.Plain(open);
        AutomationProperties.SetName(open, lacks ? T("{0}，{1}", title, T("要授权")) : title);
        AutomationProperties.SetHelpText(open, added ? T("打开它的设置") : T("看看它能做什么、要什么授权"));
        open.Click += (_, _) => Open();

        var row = new Grid { ColumnSpacing = 10 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.Children.Add(open);
        if (!added)
        {
            var add = new Button { Content = T("添加"), Style = Theme.Style("AccentButtonStyle"), VerticalAlignment = VerticalAlignment.Center };
            AutomationProperties.SetName(add, T("添加「{0}」", title));
            add.Click += (_, _) => AddPlugin(plugin);
            Grid.SetColumn(add, 1);
            row.Children.Add(add);
        }

        var chevron = new FontIcon { Glyph = Glyphs.ChevronRight, FontSize = 11, Foreground = Theme.TertiaryText(), VerticalAlignment = VerticalAlignment.Center };
        chevron.Tapped += (_, _) => Open();
        Grid.SetColumn(chevron, 2);
        row.Children.Add(chevron);
        var card = SettingsUi.Row(row);
        card.Tag = "plugin:" + key;
        return card;
    }

    /// <summary>添加着、缺授权（mac missingPermissions）：Windows 上只有睡眠关蓝牙要授权（无线电）；查过、没允许时算缺（没蓝牙另说）。</summary>
    private static bool LacksAccess(Feature plugin)
        => plugin == Feature.BluetoothSnooze && BluetoothSnoozeHost.HasBluetooth != false &&
           BluetoothSnoozeHost.Access is { } access && access != RadioAccessStatus.Allowed;

    /// <summary>添加（mac PluginsPage.add）：打开开关（ShellRuntime 看着设置起后台），换到它自己的设置页（产品体检 A4：添加了就有下一步）。</summary>
    private void AddPlugin(Feature plugin)
    {
        Features.Set(plugin, true);
        BuildPage(Features.Key(plugin));
    }

    /// <summary>
    /// 一个插件的介绍页（mac PluginIntroPage）：页头是色块、名字、一句话；下面一张图和添加那一行、三句以内的说明和设了键的动作、
    /// 要的授权（只有睡眠关蓝牙）、折着的「更多」。添加了以后这一页留着，那一行换成「已添加」+「打开设置」。
    /// </summary>
    private void BuildPluginIntro(Feature plugin)
    {
        var key = Features.Key(plugin);
        var icon = KindTile.Create(FamilyForPage(key), Pages.First(entry => entry.Tag == key).Glyph, 40);
        icon.VerticalAlignment = VerticalAlignment.Center;
        var (_, status) = AddDetailHeader(PageTitle("plugins"), Features.Title(plugin), icon);
        status.Text = Features.Blurb(plugin);

        var added = Features.IsOn(plugin);
        Button action;
        if (added)
        {
            action = new Button { Content = T("打开设置") };
            action.Click += (_, _) => BuildPage(key);
        }
        else
        {
            action = new Button { Content = T("添加"), Style = Theme.Style("AccentButtonStyle") };
            AutomationProperties.SetName(action, T("添加「{0}」", Features.Title(plugin)));
            action.Click += (_, _) => AddPlugin(plugin);
        }

        if (PluginPicture.Create(key) is { } picture)
        {
            _content.Children.Add(SettingsUi.Row(picture));
        }

        _content.Children.Add(SettingsUi.Card(
            added ? T("已添加") : T("这个插件还没添加"),
            added ? T("移除在它自己那一页的最下面；移除了设置和数据都留着") : T("添加了才出现在托盘、主界面、快捷键和启动器里"),
            action));

        // 它的全局动作（快捷键页里归它的那几行）：外面只列设了键的前几个（窗口布局有 18 个），剩下的在「更多」里
        var actions = SettingsDefaults.DefaultHotKeys.Select(entry => entry.Action)
            .Where(id => id != HotKeyActions.Home && Features.ForHotKey(id) == plugin)
            .ToList();
        var main = actions.Where(id => SettingsDefaults.BindingFor(SettingsService.Current, id).VirtualKey != 0).Take(4).ToList();
        var points = PluginCatalog.Points(key);
        AddDetailGap();
        foreach (var sentence in points.Take(2).Append(PluginCatalog.HowTo(key)))
        {
            _content.Children.Add(SettingsUi.Card(sentence, string.Empty));
        }

        foreach (var id in main)
        {
            _content.Children.Add(PluginActionRow(id));
        }

        if (Features.PluginPermission(plugin) is { } permission)
        {
            _content.Children.Add(SettingsUi.Section(T("要的授权")));
            _content.Children.Add(PluginPermissionRow(permission.Title, permission.Reason));
        }

        AddDetailGap();
        AddMore(points.Skip(2).Select(point => SettingsUi.Card(point, string.Empty))
            .Concat(actions.Except(main).Select(PluginActionRow))
            .Concat(PluginFacts(key))
            .ToList());
    }

    /// <summary>介绍页里一个全局动作：名字，右边是现在的键（没设的写「未设置」）。</summary>
    private static Border PluginActionRow(string action)
    {
        var set = SettingsDefaults.BindingFor(SettingsService.Current, action).VirtualKey != 0;
        FrameworkElement keys = set
            ? (FrameworkElement)SettingsUi.KeyCaps(HotKeyManager.FormatFor(action))
            : new TextBlock { Text = T("未设置"), Foreground = Theme.TertiaryText(), VerticalAlignment = VerticalAlignment.Center };
        return SettingsUi.Card(SettingsDefaults.RowTitleShown(action), string.Empty, keys);
    }

    /// <summary>
    /// 「要的授权」那一行（mac PluginPermissionRow 不带「去授权」的样子）：24 的灰色块、名字、为什么要，右边只写状态：允许了一个绿勾、
    /// 没允许「还没允许」、还没问过「用到时系统会问」（添加之前不去问）。
    /// </summary>
    private static Border PluginPermissionRow(string title, string reason)
    {
        var access = BluetoothSnoozeHost.Access;
        FrameworkElement state;
        if (access == RadioAccessStatus.Allowed)
        {
            state = new SpokenGroup
            {
                VerticalAlignment = VerticalAlignment.Center,
                Children = { new FontIcon { Glyph = Glyphs.CheckCircle, FontSize = 16, Foreground = Theme.Success() } },
            };
            AutomationProperties.SetName(state, T("已授权"));
        }
        else
        {
            state = new TextBlock
            {
                Text = access is null ? T("用到时系统会问") : T("还没允许"),
                Foreground = Theme.SecondaryText(),
                VerticalAlignment = VerticalAlignment.Center,
            };
        }

        var row = SettingsUi.Card(title, reason, state, leading: KindTile.Create("general", Pages.First(entry => entry.Tag == "bluetoothSnooze").Glyph, 24));
        if (row.Child is Grid grid)
        {
            // 色块和字之间 10（同推进行）
            grid.ColumnSpacing = 10;
        }

        return row;
    }

    /// <summary>
    /// 介绍页最下面折着的「更多」（mac PluginIntroPage 的 showsMore）：整行是一颗按钮，点了箭头朝下、下面露出 rows，再点收起；
    /// 不带动画（同 mac）。rows 一次建好藏着：GroupCards 盯着显隐，露出来时接进同一个框。
    /// </summary>
    private void AddMore(IReadOnlyList<Border> rows)
    {
        var chevron = new FontIcon { Glyph = Glyphs.ChevronRight, FontSize = Theme.Size.Caption, Foreground = Theme.TertiaryText(), VerticalAlignment = VerticalAlignment.Center };
        var button = new Button
        {
            Content = SettingsUi.Card(T("更多"), string.Empty, chevron),
            Padding = new Thickness(0),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Background = new SolidColorBrush(Microsoft.UI.Colors.Transparent),
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(0),
        };
        SettingsUi.Plain(button);
        AutomationProperties.SetName(button, T("更多"));
        AutomationProperties.SetItemStatus(button, T("已折叠"));
        var open = false;
        button.Click += (_, _) =>
        {
            open = !open;
            chevron.Glyph = open ? Glyphs.ChevronDown : Glyphs.ChevronRight;
            AutomationProperties.SetItemStatus(button, open ? T("已展开") : T("已折叠"));
            foreach (var row in rows)
            {
                row.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
            }
        };
        _content.Children.Add(button);
        foreach (var row in rows)
        {
            row.Visibility = Visibility.Collapsed;
            _content.Children.Add(row);
        }
    }

    /// <summary>「后台」「同步」两行（介绍页的「更多」、插件页底「关于这个插件」共用；长句写成那一行的副标题，同 mac）。</summary>
    private static Border[] PluginFacts(string key) => new[]
    {
        SettingsUi.Card(T("后台"), PluginCatalog.Background(key)),
        SettingsUi.Card(T("同步"), PluginCatalog.SyncText(key)),
    };

    /// <summary>
    /// 插件页最后一组「关于这个插件」（mac PluginAboutSection）：后台、同步，最后一行「X插件」+「移除」。移除 = 关掉，设置和数据留着；
    /// 移除了回插件页、描出它那一行两秒（mac：正看着的插件页被移除了回「插件」、focusedPlugin）。
    /// </summary>
    private void AddPluginAbout(Feature plugin)
    {
        var key = Features.Key(plugin);
        var title = Features.Title(plugin);
        _content.Children.Add(SettingsUi.Section(T("关于这个插件")));
        foreach (var fact in PluginFacts(key))
        {
            _content.Children.Add(fact);
        }

        var remove = new Button { Content = T("移除") };
        AutomationProperties.SetName(remove, T("移除「{0}」插件", title));
        remove.Click += (_, _) =>
        {
            Features.Set(plugin, false);
            BuildPage("plugins");
            RingPlugin(key);
        };
        _content.Children.Add(SettingsUi.Card(T("{0}插件", title), PluginCatalog.RemoveDetail(key), remove));
    }

    /// <summary>插件页上那个插件的一行描两秒强调色（同搜索落行的 Ring；晚一拍，页面刚建好时还没排好）。</summary>
    private void RingPlugin(string key)
    {
        if (_content.Children.OfType<FrameworkElement>().FirstOrDefault(row => row.Tag as string == "plugin:" + key) is not { } target)
        {
            return;
        }

        DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, () =>
        {
            if (target.XamlRoot is not null)
            {
                Ring(target);
            }
        });
    }

    /// <summary>
    /// 从启动器「添加…插件」来（mac AppDelegate.showPlugin，插件页改版 G1）：推进那个插件的介绍页——不直接添加，先看清能做什么；
    /// 已经添加了就是它的设置页。开着对话框时不换页（PLAN-v29 E5，同 OpenReminder）。
    /// </summary>
    public void FocusPlugin(string key)
    {
        if (HasOpenPopups())
        {
            return;
        }

        if (Features.ForPage(key) is { } plugin && Features.IsOn(plugin))
        {
            BuildPage(key);
            return;
        }

        OpenDetail("plugins", key);
    }
}
