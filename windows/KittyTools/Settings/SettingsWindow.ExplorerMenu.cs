// 设置 › 资源管理器右键（插件，PLAN-v33；PLAN-v45 照 mac 2026-12-09「访达右键下一版」Settings/FinderMenuTab.swift、FinderMenuPreview.swift、CompressSkipPage.swift 改版）。
// 从 设置 › 插件 推进来；顶上没有「启用」，页底「关于这个插件」（AddPluginAbout，PLAN-v44）。几组（同 mac 的顺序，Windows 没有的几组不列）：
// 「资源管理器右键」——在哪右键（经典右键菜单；Windows 11 在「显示更多选项」里）、这台电脑自带的 tar 能做什么（mac 这一组是扩展开没开、控制访达的授权）；
// 「右键菜单」——上面一块菜单预览（一句「右键 [文件 | 图片 | 压缩包 | 空白处] 时：」切换右键的是什么，画出第一层和「Kitty Tools ▸」展开的那一层，
//   排法 ExplorerMenuRules.Preview，和写进注册表的 Layout 一个排法），接着「菜单里显示图标」，下面每一项一行：色块和名字、ⓘ（做法、规则）、
//   三选一（第一层 / 收进「Kitty Tools」/ 不显示）；预览切到的那种右键里没有的那一项色块变淡、名字变浅、下面写它什么时候才有。改了预览当场跟着变。
//   「压缩为」下面跟一行「压缩时跳过 ›」（推进去一页，同 mac CompressSkipPage），「自己的脚本」下面跟一行「管理脚本 ›」（.NewLaunch.cs）；
//   预览里脚本一个一行，只画这种右键里会出的（同 mac shownScripts）。
//   色块就是右键菜单里那一项的图标：按类别上色（ExplorerMenuRules.Tint）、同一个符号（ExplorerIcons.Glyph），预览里也画它（PLAN-v45 复查 §7.1 #26 #29）；
//   预览整块读屏读成「右键菜单预览」，里面一行行不单独读（同 mac children: .combine，复查 #27）。
// 页底「高级」：「压缩和解压」一组里的解压后把压缩包移到回收站（mac 12-09 B2 挪进「高级…」，复查 #41 照 mac 套组标题）。行为在 ExplorerMenu/。
// mac 的「常用文件夹」「在 App 中打开」两组和模板文件夹、⌘X ⌘V Windows 没有（PLAN-v33 §2、PLAN-v45 §2）。
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Automation.Peers;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    private bool _explorerMenuHooked;

    /// <summary>预览右键的是什么（换页不清：回来还是上次切到的那种）。</summary>
    private ExplorerTarget _explorerTarget = ExplorerTarget.File;

    /// <summary>每一项那一行（预览切换时原地变淡 / 写什么时候才有）。</summary>
    private readonly List<(ExplorerItem Item, Border Card, FrameworkElement Tile, TextBlock? Heading)> _explorerRows = new();

    private ExplorerPreviewBox? _explorerPreview;

    private void BuildExplorerMenu()
    {
        if (_subpage == "skip")
        {
            BuildCompressSkip();
            return;
        }

        if (_subpage == ExplorerScriptsSub)
        {
            BuildExplorerScripts();
            return;
        }

        if (_subpage == SettingsIndex.Advanced)
        {
            AddAdvancedHeader("finderMenu");
            _content.Children.Add(SettingsUi.Section(T("压缩和解压")));
            Anchor("finderMenu.trashAfterExtract", AddToggle(T("解压后把压缩包移到回收站"), T("解压成功了才移；在回收站里能还原，顶部提示上也能放回"),
                SettingsService.Current.FinderTrashAfterExtract, isOn =>
                {
                    SettingsService.Current.FinderTrashAfterExtract = isOn;
                    SettingsService.Save();
                }, T("右键「解压到这里」「解压到…」解压好了，压缩包挪进回收站；解压出错时留在原处。")));
            return;
        }

        SetPluginBack();
        AddHeader(PageHeader("finderMenu"));
        if (!_explorerMenuHooked)
        {
            // 问完 tar：正看着这一页就重画「系统自带的 tar」那一行和预览（没有 tar 时压缩解压不出）
            _explorerMenuHooked = true;
            void Changed() => DispatcherQueue.TryEnqueue(() =>
            {
                if (_currentPage == "finderMenu" && _subpage is null)
                {
                    BuildPage("finderMenu");
                }
            });
            ExplorerMenuHost.Changed += Changed;
            _releases.Add(() => ExplorerMenuHost.Changed -= Changed);
        }

        var settings = SettingsService.Current;
        _content.Children.Add(Anchor("finderMenu.menu", (FrameworkElement)SettingsUi.Section(T("资源管理器右键"), null,
            T("在资源管理器里右键文件、文件夹，或者文件夹窗口的空白处，就有下面开着的这几项。Windows 11 上它们在「显示更多选项」里（或者右键时按住 Shift、按 Shift + F10）。一次最多选 100 样（系统给的上限）。只写这个用户自己的注册表，移除插件就删干净。"))));
        var (tarText, tarProblem) = TarStatus();
        _content.Children.Add(SettingsUi.Card(T("系统自带的 tar"), tarText, problem: tarProblem));

        _content.Children.Add(Anchor("finderMenu.items", (FrameworkElement)SettingsUi.Section(T("右键菜单"), null,
            T("上面是在资源管理器里右键时我们这几项的样子。每一项可以放在第一层、收进最后一项「Kitty Tools」，或者不显示；收进去的那一组最后是「自定菜单…」，点了回到这里。"))));
        _content.Children.Add(ExplorerPreviewLead());
        _explorerPreview = new ExplorerPreviewBox { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 8) };
        AutomationProperties.SetName(_explorerPreview, T("右键菜单预览"));
        _content.Children.Add(_explorerPreview);

        // 归别的功能的：翻译图中文字跟着「翻译」、钉到屏幕跟着「截图」（同 mac featureOn）；没有 tar 时压缩解压不列
        // 自己的脚本归启动器：启动器开着就列（「脚本命令」关着时预览里没有，推进去的那一页说一声、带「去打开」，同 mac）
        var items = ExplorerMenuRules.Rows.Where(item => item == ExplorerItem.Scripts ? Features.IsOn(Feature.Launcher) : ExplorerMenuHost.Listed(item)).ToList();
        _explorerRows.Clear();
        RefreshExplorerPreview();
        // 第一屏是上面那一组和预览；开关和头几行、别的行、页底分三批补（PLAN-v53，mac LaterSections）
        Later(() =>
        {
            // 整个菜单带不带图标（mac issue #85）：紧跟在预览下面，拨了预览当场变
            Anchor("finderMenu.icons", AddToggle(T("菜单里显示图标"), string.Empty, settings.FinderMenuIcons, isOn =>
            {
                settings.FinderMenuIcons = isOn;
                SettingsService.Save();
                RefreshExplorerPreview();
            }, T("关掉后整个菜单都不带图标，和资源管理器自己那些没有图标的项排齐。")));
            AddExplorerItems(items.Take(4));
        });
        Later(() => AddExplorerItems(items.Skip(4)));
        Later(() =>
        {
            AddAdvancedRow("finderMenu");
            AddPluginAbout(Feature.FinderMenu);
        });
    }

    /// <summary>接着加几项（一项一行）；「压缩为」下面跟一行「压缩时跳过 ›」，「自己的脚本」下面跟一行「管理脚本 ›」。</summary>
    private void AddExplorerItems(IEnumerable<ExplorerItem> items)
    {
        foreach (var item in items)
        {
            AddExplorerItem(item);
            if (item == ExplorerItem.Compress)
            {
                // 压缩时跳过（mac FinderMenuTab：跟在「压缩为」下面、缩进到名字那一列，它是「压缩为」的一项设置）：小字写跳哪几个、几条写错了，
                // 开关和列表在推进去的那一页
                var skipRow = Anchor("finderMenu.compressSkip", AddSubpageRow(T("压缩时跳过"), TarArchives.SkipSummary(SettingsService.Current.FinderCompressSkip),
                    () => OpenSubpage("finderMenu", "skip")));
                if (skipRow.Content is Border skipCard)
                {
                    SettingsUi.MarkChild(skipCard);
                }
            }
            else if (item == ExplorerItem.Scripts)
            {
                AddExplorerScriptsRow();
            }
        }

        RefreshExplorerRows();
    }

    /// <summary>预览上面那一句「右键 [文件 | 图片 | 压缩包 | 空白处] 时：」（mac 用户真机反馈：光一排分段控件看不出切的是什么）。</summary>
    private FrameworkElement ExplorerPreviewLead()
    {
        var targets = Enum.GetValues<ExplorerTarget>();
        var line = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 0) };
        line.Children.Add(new TextBlock { Text = L10n.Id("finderMenu.preview.lead", "右键"), VerticalAlignment = VerticalAlignment.Center });
        line.Children.Add(SettingsUi.Segmented(new[] { T("文件"), T("图片"), T("压缩包"), T("空白处") }, Array.IndexOf(targets, _explorerTarget), index =>
        {
            _explorerTarget = targets[index];
            RefreshExplorerPreview();
        }, T("右键的是"), nextFrame: true));
        line.Children.Add(new TextBlock { Text = L10n.Id("finderMenu.preview.trail", "时："), VerticalAlignment = VerticalAlignment.Center });
        return line;
    }

    /// <summary>
    /// 每一项一行（mac ItemToggle）：左边色块和名字（同菜单里的叫法），右边 ⓘ（做法、规则）和三选一；预览切到的那种右键里没有这一项时色块变淡、
    /// 名字变浅、下面写它什么时候才有（选单照样能改）。改了只写变了的那个键（ExplorerMenuHost.SetPlacement），菜单当场重写（ExplorerMenuHost 听着设置）。
    /// </summary>
    private void AddExplorerItem(ExplorerItem item)
    {
        var choices = new[] { ExplorerPlacement.Top, ExplorerPlacement.Group, ExplorerPlacement.Off };
        var title = ExplorerMenuRules.Title(item);
        var combo = SettingsUi.Combo(new[] { T("第一层"), T("收进「Kitty Tools」"), T("不显示") },
            Array.IndexOf(choices, ExplorerMenuHost.SettingPlacement(item)), index =>
            {
                ExplorerMenuHost.SetPlacement(item, choices[index]);
                RefreshExplorerPreview();
            }, title);
        // 定宽：几行的选单对齐（「收进「Kitty Tools」」最宽，同 mac 200 定宽）
        combo.Width = 200;
        // 行首就是菜单里那一项的图标：按类别上色的方块（同 mac FinderMenuTile，复查 §7.1 #29）
        var tile = ExplorerTile(ExplorerMenuRules.Tint(item), ExplorerIcons.Glyph(item), 24);
        var card = SettingsUi.Card(title, string.Empty, combo, leading: tile, info: ExplorerMenuRules.Info(item));
        _content.Children.Add(card);
        // 名字（卡里文字那一列的第一行；色块是 Border、ⓘ 和选单那一列排在它后面）：这种右键里没有这一项时变浅
        var heading = (card.Child as Grid)?.Children.OfType<StackPanel>().FirstOrDefault()?.Children.FirstOrDefault() as TextBlock;
        _explorerRows.Add((item, card, tile, heading));
    }

    /// <summary>
    /// 一项的色块：颜色、符号同右键菜单里那个 .ico（ExplorerIcons 画的），样子是设置页的色块（KindTile 的渐变和描边）。设置页那一行 24、预览里 16。
    /// </summary>
    private static Border ExplorerTile((byte R, byte G, byte B) tint, string glyph, double size)
    {
        var tile = KindTile.Create(Windows.UI.Color.FromArgb(255, tint.R, tint.G, tint.B), size);
        // 装饰：设置页那一行读卡片的名字，预览整块读「右键菜单预览」
        tile.Child = Raw(new FontIcon
        {
            Glyph = glyph,
            FontSize = size * 9.5 * 1.29 / 16, // 同 ExplorerIcons：mac 9.5 点的符号放 16 点的方块
            Foreground = new SolidColorBrush(Windows.UI.Color.FromArgb(255, 255, 255, 255)),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        });
        return tile;
    }

    /// <summary>每一行按预览切到的那种右键里有没有它变淡 / 写什么时候才有。</summary>
    private void RefreshExplorerRows()
    {
        foreach (var (item, card, tile, heading) in _explorerRows)
        {
            // 同 mac：色块淡到 0.4、名字变浅，写它什么时候才有（Windows 写在名字下面那一行）；读屏连那一句一起读
            var absence = ExplorerMenuRules.Absence(item, _explorerTarget);
            tile.Opacity = absence is null ? 1 : 0.4;
            SettingsUi.SetDescription(card, absence ?? string.Empty);
            if (absence is null)
            {
                heading?.ClearValue(TextBlock.ForegroundProperty);
            }
            else if (heading is not null)
            {
                heading.Foreground = Theme.SecondaryText();
            }

            var title = ExplorerMenuRules.Title(item);
            AutomationProperties.SetName(card, absence is null ? title : T("{0}，{1}", title, absence));
        }
    }

    /// <summary>预览切换、改了一项放哪、拨了图标：重画预览，各行跟着变。</summary>
    private void RefreshExplorerPreview()
    {
        RefreshExplorerRows();
        if (_explorerPreview is null)
        {
            return;
        }

        var icons = SettingsService.Current.FinderMenuIcons;
        // 每一行的图标（关掉「菜单里显示图标」时一个都不画，同 Layout 一个 Icon 都不写）：每一项是它那一类颜色的方块，「Kitty Tools」是 App 图标
        FrameworkElement? Icon(ExplorerItem item) => icons ? ExplorerTile(ExplorerMenuRules.Tint(item), ExplorerIcons.Glyph(item), 16) : null;
        // 自己的脚本：这种右键里会出的那几个，一个一行，写了表情的画表情（同 mac FinderScriptIcon）
        var extension = _explorerTarget switch { ExplorerTarget.Image => "png", ExplorerTarget.Archive => "zip", _ => "txt" };
        var selected = _explorerTarget == ExplorerTarget.Blank ? Array.Empty<(string, bool)>() : new[] { (extension, false) };
        var scripts = ExplorerMenuHost.MenuScripts().Where(script => ScriptScope.Matches(script.When, selected)).ToList();
        FrameworkElement ScriptTile(ExplorerScript script) => ExplorerMenuRules.EmojiOf(script.Icon) is { } emoji
            ? new TextBlock { Text = emoji, FontSize = 13, HorizontalAlignment = HorizontalAlignment.Center }
            : ExplorerTile(ExplorerMenuRules.GreyTint, ExplorerIcons.Glyph(ExplorerItem.Scripts), 16);
        IEnumerable<FrameworkElement> Lines(ExplorerItem item) => item == ExplorerItem.Scripts
            ? scripts.Select(script => ExplorerMenuRow(script.Title, icons ? ScriptTile(script) : null, submenu: false, highlighted: false))
            : ExplorerMenuRules.MenuLabels(item).Select(label => ExplorerMenuRow(label, Icon(item), ExplorerMenuRules.HasSubmenu(item), highlighted: false));
        var (top, group) = ExplorerMenuRules.Preview(_explorerTarget, ExplorerMenuHost.Placement, scripts.Count > 0);
        var columns = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 2 };
        var first = ExplorerMenuBox();
        foreach (var item in top)
        {
            foreach (var line in Lines(item))
            {
                first.Children.Add(line);
            }
        }

        if (group.Count > 0)
        {
            first.Children.Add(ExplorerMenuRow(Paths.ProductName, icons ? AppIconImage(16) : null, submenu: true, highlighted: true));
        }

        if (top.Count == 0 && group.Count == 0)
        {
            first.Children.Add(Raw(new TextBlock
            {
                Text = T("右键里没有我们的项"),
                Foreground = Theme.SecondaryText(),
                Margin = new Thickness(8, 3, 8, 3),
            }));
        }

        columns.Children.Add(ExplorerMenuFrame(first));
        if (group.Count > 0)
        {
            // 子菜单从「Kitty Tools」那一行展开（同系统菜单：子菜单的第一行和那一行对齐）；子菜单里的项同样带图标（同 Layout）
            var second = ExplorerMenuBox();
            foreach (var item in group)
            {
                foreach (var line in Lines(item))
                {
                    second.Children.Add(line);
                }
            }

            // 「自定菜单…」紧接着，不画分隔线：写进注册表的级联里也没有（同 mac 不加分隔线）；灰方块
            second.Children.Add(ExplorerMenuRow(T("自定菜单…"),
                icons ? ExplorerTile(ExplorerMenuRules.GreyTint, Glyphs.StyleSliders, 16) : null, submenu: false, highlighted: false));
            var frame = ExplorerMenuFrame(second);
            frame.Margin = new Thickness(0, first.Children.Count > 1 ? (first.Children.Count - 1) * ExplorerRowHeight : 0, 0, 0);
            columns.Children.Add(frame);
        }

        // 预览整块是一个读屏对象「右键菜单预览」（复查 §7.1 #27，同 mac children: .combine）：里面的字、图标、› 都是 Raw（ExplorerMenuRow、ExplorerTile 里设）
        _explorerPreview.Children.Clear();
        _explorerPreview.Children.Add(columns);
    }

    private static TElement Raw<TElement>(TElement element) where TElement : UIElement
    {
        AutomationProperties.SetAccessibilityView(element, AccessibilityView.Raw);
        return element;
    }

    private const double ExplorerRowHeight = 30;

    private static StackPanel ExplorerMenuBox() => new() { Width = 220 };

    /// <summary>预览里的一个菜单（只是示意：资源管理器自己的项不画，样子照经典右键菜单——浅底、细边、阴影由卡片底色代替）。</summary>
    private static Border ExplorerMenuFrame(StackPanel rows) => new()
    {
        Child = rows,
        Padding = new Thickness(4),
        CornerRadius = new CornerRadius(8),
        BorderThickness = new Thickness(1),
        BorderBrush = Theme.Brush("SurfaceStrokeColorFlyoutBrush", Theme.Value(0xE0E0E0, 0x404040)),
        Background = Theme.Brush("AcrylicInAppFillColorDefaultBrush", Theme.Value(0xF9F9F9, 0x2C2C2C)),
        VerticalAlignment = VerticalAlignment.Top,
    };

    /// <summary>预览菜单里的一行：图标（没有就空着那一格，同菜单里字对齐）、名字、有下一层的行尾 ›；展开着的那一行是菜单的悬停底色。</summary>
    private static FrameworkElement ExplorerMenuRow(string text, FrameworkElement? icon, bool submenu, bool highlighted)
    {
        var grid = new Grid { Height = ExplorerRowHeight, ColumnSpacing = 10, Padding = new Thickness(8, 0, 8, 0) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        if (icon is not null)
        {
            icon.VerticalAlignment = VerticalAlignment.Center;
            grid.Children.Add(Raw(icon));
        }

        var label = Raw(new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxLines = 1 });
        Grid.SetColumn(label, 1);
        grid.Children.Add(label);
        if (submenu)
        {
            var chevron = Raw(new FontIcon { Glyph = Glyphs.ChevronRight, FontSize = 10, Foreground = Theme.SecondaryText() });
            Grid.SetColumn(chevron, 2);
            grid.Children.Add(chevron);
        }

        return new Border
        {
            Child = grid,
            CornerRadius = new CornerRadius(4),
            Background = highlighted ? Theme.Brush("SubtleFillColorSecondaryBrush", Theme.Value(0xEDEDED, 0x383838)) : null,
        };
    }

    /// <summary>「系统自带的 tar」那一行：版本和能打、能解的格式；没有 tar 时是问题。</summary>
    private static (string Text, bool Problem) TarStatus()
    {
        if (!ExplorerMenuHost.Probed)
        {
            return (T("正在检查…"), false);
        }

        if (ExplorerMenuHost.TarMissing)
        {
            return (T("这台电脑上没有系统自带的 tar（System32\\tar.exe）：右键里没有压缩、解压"), true);
        }

        var caps = ExplorerMenuHost.Caps;
        var write = Core.L10n.List(TarArchives.Writable(caps).Select(TarArchives.Title));
        var read = Core.L10n.List(TarArchives.ReadableSuffixes(caps).Select(suffix => suffix[1..].ToUpperInvariant()));
        var version = $"{caps.Major}.{caps.Minor}";
        return caps.Lzma
            ? (T("版本 {0}。能打成 {1}；能解 {2}", version, write, read), false)
            : (T("版本 {0}。能打成 {1}；能解 {2}。Windows 10 自带的这一版不认 7Z、TAR.XZ", version, write, read), false);
    }

    /// <summary>
    /// 设置 › 资源管理器右键 › 压缩时跳过（同 mac CompressSkipPage）：常见的两组一项一个开关；「另外跳过的」一个框的列表，写错的那条右边橙字说为什么不算，
    /// 标题右边「+ −」：「+」弹小框加名字（逗号隔开能一次加几个，结尾的「\」「/」去掉；检查在 Core TarArchives.SkipAdditions）。存法不变：还是那一行逗号隔开的字（导出、同步照认）。
    /// ponytail: 列表里的一条不能就地改名，删了再加；同 mac。
    /// </summary>
    private void BuildCompressSkip()
    {
        var settings = SettingsService.Current;
        var entries = TarArchives.SkipEntries(settings.FinderCompressSkip);
        AddSubpageHeader("finderMenu", "skip", T("文件夹里叫这些名字的文件和文件夹，都不压进去"));

        void Store(List<string> list)
        {
            settings.FinderCompressSkip = TarArchives.JoinSkip(list);
            SettingsService.Save();
            BuildPage("finderMenu");
        }

        var presetNames = TarArchives.SkipPresets.SelectMany(group => group.Items.Select(item => item.Name)).ToHashSet(StringComparer.Ordinal);
        foreach (var (title, items) in TarArchives.SkipPresets)
        {
            // 两组常见的名字：组名、说明存中文、显示时 T；名字本身（node_modules…）不翻
            _content.Children.Add(SettingsUi.Section(T(title)));
            foreach (var (name, detail) in items)
            {
                var preset = name;
                AddToggle(name, T(detail), entries.Contains(preset), isOn =>
                {
                    var list = TarArchives.SkipEntries(settings.FinderCompressSkip);
                    list.Remove(preset);
                    if (isOn)
                    {
                        list.Add(preset);
                    }

                    Store(list);
                });
            }
        }

        _content.Children.Add(SettingsUi.Footnote(T("Mac 自己的隐藏文件（.DS_Store、._*、__MACOSX）总会跳过，不用加。")));

        // 另外跳过的（mac CompressSkipPage）：一个框的列表，写错的那一条右边橙字说为什么不算；标题右边「+ −」，「+」弹一个小框加名字。
        // 名单没有先后，不能拖（mac 的 List 不能排序）；点一行再按「−」或 Delete 移除
        var listName = T("另外跳过的");
        // 「+」：一个小框（mac SkipNameForm 的 popover）——打字时就说哪里不对，Enter 或「添加」加进去、收起
        var box = new TextBox { PlaceholderText = T("比如 build、*.tmp") };
        AutomationProperties.SetName(box, T("名字"));
        var hint = T("* 代表任意几个字；几个名字用逗号隔开，一次加进去");
        var note = new TextBlock { Text = hint, TextWrapping = TextWrapping.Wrap, FontSize = Theme.FontSize("Kitty.FontSize.Label"), Foreground = Theme.SecondaryText() };
        var confirm = new Button { Content = T("添加"), Style = Theme.Style("AccentButtonStyle"), IsEnabled = false, HorizontalAlignment = HorizontalAlignment.Right };
        Motion.PressScale(confirm);
        var form = new StackPanel { Spacing = 8, Width = 280 };
        form.Children.Add(new TextBlock { Text = T("跳过叫这个名字的文件和文件夹"), FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
        form.Children.Add(box);
        form.Children.Add(note);
        form.Children.Add(confirm);
        var flyout = new Flyout { Content = form, Placement = Microsoft.UI.Xaml.Controls.Primitives.FlyoutPlacementMode.Bottom };
        box.TextChanged += (_, _) =>
        {
            var (names, problem) = TarArchives.SkipAdditions(box.Text, settings.FinderCompressSkip);
            note.Text = problem ?? hint;
            note.Foreground = problem is null ? Theme.SecondaryText() : Theme.Caution();
            confirm.IsEnabled = names.Count > 0;
        };
        void Add()
        {
            var names = TarArchives.SkipAdditions(box.Text, settings.FinderCompressSkip).Names;
            if (names.Count == 0)
            {
                return;
            }

            flyout.Hide();
            Store(TarArchives.SkipEntries(settings.FinderCompressSkip).Concat(names).ToList());
        }

        confirm.Click += (_, _) => Add();
        box.KeyDown += (_, args) =>
        {
            if (args.Key == Windows.System.VirtualKey.Enter)
            {
                args.Handled = true;
                Add();
            }
        };
        flyout.Opened += (_, _) => box.Focus(FocusState.Programmatic);
        var add = new Button { Flyout = flyout };
        AutomationProperties.SetName(add, T("添加名字"));
        ToolTipService.SetToolTip(add, T("添加名字"));
        _content.Children.Add(SettingsUi.Section(listName, trailing: ListEditBar(listName, add, T("移除所选的名字"))));
        var applied = TarArchives.SkipNames(settings.FinderCompressSkip).ToHashSet(StringComparer.Ordinal);
        var rows = new List<Border>();
        foreach (var entry in entries.Where(value => !presetNames.Contains(value)))
        {
            var name = entry;
            var problem = TarArchives.SkipProblem(name) is { } wrong ? T("{0}，这条不算", wrong)
                : applied.Contains(name) ? null
                : T("超过 50 个了，这条不算");
            var line = new Grid { ColumnSpacing = 8 };
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            line.Children.Add(new TextBlock { Text = name, MaxLines = 1, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
            if (problem is not null)
            {
                var reason = new TextBlock
                {
                    Text = problem,
                    FontSize = Theme.FontSize("Kitty.FontSize.Label"),
                    Foreground = Theme.Caution(),
                    VerticalAlignment = VerticalAlignment.Center,
                };
                Grid.SetColumn(reason, 1);
                line.Children.Add(reason);
            }

            var row = SettingsUi.Row(line);
            AddPickedMark(row);
            AutomationProperties.SetName(row, problem is null ? name : T("{0}，{1}", name, problem));
            ToolTipService.SetToolTip(row, name);
            // 「−」和 Delete 走这一项（ListEditBar / ListKey 认「删除」）
            SettingsUi.RememberAction(row, T("删除"), true, () =>
            {
                var list = TarArchives.SkipEntries(settings.FinderCompressSkip);
                list.Remove(name);
                Store(list);
            });
            rows.Add(row);
        }

        if (rows.Count == 0)
        {
            _content.Children.Add(SettingsUi.Row(new TextBlock { Text = T("还没有：点右上角的「+」加一个名字"), Foreground = Theme.SecondaryText() }, vertical: 8));
        }
        else
        {
            _content.Children.Add(ReorderableList(rows, listName, null));
        }

        _content.Children.Add(SettingsUi.Footnote(
            T("* 代表任意几个字、? 代表一个字，比如 *.tmp 跳过所有 .tmp 文件；只认名字、不认路径，不分大小写。右键选中的那几样自己照压，只跳它们里面的。")));
    }
}

/// <summary>
/// 设置 › 资源管理器右键 的菜单预览外面那一层（复查 §7.1 #27）：整块念成一个，名字「右键菜单预览」挂在它上面，
/// 里面的字、图标都设成 Raw（同 mac 预览 .accessibilityElement(children: .combine) + accessibilityLabel）。
/// </summary>
internal sealed partial class ExplorerPreviewBox : Grid
{
    protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);
}
