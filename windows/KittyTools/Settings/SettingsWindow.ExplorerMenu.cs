// 设置 › 资源管理器右键（插件，PLAN-v33，照 mac Settings/FinderMenuTab.swift、CompressSkipPage.swift）。从 设置 › 插件 推进来；顶上没有「启用」，页底「移除插件」。
// 几组（同 mac 的顺序，Windows 没有的几组不列）：
// 「资源管理器右键」——在哪右键（经典右键菜单；Windows 11 在「显示更多选项」里）、这台电脑自带的 tar 能做什么（mac 这一组是扩展开没开、控制访达的授权）；
// 「新建文件」「拷贝」「整理文件」「压缩和解压」——每一项一个开关（键同 mac FinderMenuItem）；「压缩和解压」里另有「压缩时跳过 ›」（推进去一页，同 mac
// CompressSkipPage：常见的几项一项一个开关，另外跳过的一行一个、能加能删，存法还是 mac 那一行逗号隔开的字）和「解压后把压缩包移到回收站」。
// mac 的「隐藏、哈希、删除」「常用文件夹」「在 App 中打开」「⌘X ⌘V」几组 Windows 没有（PLAN-v33 §3）。行为在 ExplorerMenu/。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    private bool _explorerMenuHooked;

    private void BuildExplorerMenu()
    {
        if (_subpage == "skip")
        {
            BuildCompressSkip();
            return;
        }

        SetBack(T("插件"), T("返回全部插件"), () => BuildPage("plugins"));
        AddHeader(PageHeader("finderMenu"));
        if (!_explorerMenuHooked)
        {
            // 问完 tar：正看着这一页就重画「系统自带的 tar」那一行
            _explorerMenuHooked = true;
            ExplorerMenuHost.Changed += () => DispatcherQueue.TryEnqueue(() =>
            {
                if (_currentPage == "finderMenu" && _subpage is null)
                {
                    BuildPage("finderMenu");
                }
            });
        }

        var settings = SettingsService.Current;
        _content.Children.Add(Anchor("finderMenu.menu", (FrameworkElement)SettingsUi.Section(T("资源管理器右键"), null,
            T("在资源管理器里右键文件、文件夹，或者文件夹窗口的空白处，右键菜单里有一项「Kitty Tools」，下面是开着的这几项。Windows 11 上它在「显示更多选项」里（或者右键时按住 Shift、按 Shift + F10）。一次最多选 100 样（系统给的上限）。只写这个用户自己的注册表，移除插件就删干净。"))));
        var (tarText, tarProblem) = TarStatus();
        _content.Children.Add(SettingsUi.Card(T("系统自带的 tar"), tarText, problem: tarProblem));

        _content.Children.Add(Anchor("finderMenu.newFile", (FrameworkElement)SettingsUi.Section(T("新建文件"), null,
            T("在文件夹窗口的空白处右键「新建文本文件」：建一个空的「文本文件.txt」，接着就能改名；重名的自动加「 (2)」。"))));
        AddExplorerItem(ExplorerItem.NewFile);

        _content.Children.Add(Anchor("finderMenu.copy", (FrameworkElement)SettingsUi.Section(T("拷贝"), null,
            T("路径是完整路径、不加引号，选了几个就一行一个，空白处是这个文件夹的路径；拷好后底部提示说一声，剪贴板历史里也有。"))));
        AddExplorerItem(ExplorerItem.CopyPath);
        AddExplorerItem(ExplorerItem.CopyName);
        AddExplorerItem(ExplorerItem.CopyText);

        _content.Children.Add(Anchor("finderMenu.organize", (FrameworkElement)SettingsUi.Section(T("整理文件"), null,
            T("点了先选一个文件夹。不会覆盖：重名的自动加「 (2)」。搬得久时底部提示显示进度、能停下，做完带「在资源管理器中显示」和「撤销」：移动的挪回原处，复制的把复制出来的移到回收站。资源管理器的 Ctrl + Z 撤不回这里做的。"))));
        AddExplorerItem(ExplorerItem.Transfer);

        _content.Children.Add(Anchor("finderMenu.archive", (FrameworkElement)SettingsUi.Section(T("压缩和解压"), null,
            T("交给 Windows 自带的 tar 做，能做哪些格式看上面「系统自带的 tar」那一行。压缩包放在旁边，重名的自动加「 (2)」；zip 里的中文名到别的系统上解开也不乱码，也不夹带 Mac 的隐藏文件（.DS_Store、._*、__MACOSX）。解压时只有一样东西就直接放在包旁边，几样就放进和包同名的文件夹；「解压到…」自己选放在哪。网上下载来的包，解出来的文件照样带着「来自网络」的标记。压缩包不能设密码（系统自带的 tar 做不到）。"))));
        AddExplorerItem(ExplorerItem.Compress);
        // 压缩时跳过（mac FinderMenuTab：跟在「压缩为」下面、缩进到名字那一列）：小字写跳哪几个、几条写错了，开关和列表在推进去的那一页
        var skipRow = Anchor("finderMenu.compressSkip", AddSubpageRow(T("压缩时跳过"), TarArchives.SkipSummary(settings.FinderCompressSkip),
            () => OpenSubpage("finderMenu", "skip")));
        if (skipRow.Content is Border skipCard)
        {
            SettingsUi.MarkChild(skipCard);
        }
        AddExplorerItem(ExplorerItem.Extract);
        AddToggle(T("解压后把压缩包移到回收站"), T("解压成功了才移；在回收站里能还原，底部提示上也能放回"),
            settings.FinderTrashAfterExtract, isOn =>
            {
                settings.FinderTrashAfterExtract = isOn;
                SettingsService.Save();
            });

        AddPluginRemove(Feature.FinderMenu);
    }

    /// <summary>每一项一个开关（名字、小字、键都从 Core ExplorerMenuRules 取）；改了菜单当场重写（ExplorerMenuHost 听着设置）。</summary>
    private void AddExplorerItem(ExplorerItem item)
        => AddToggle(ExplorerMenuRules.Title(item), ExplorerMenuRules.Detail(item), ExplorerMenuHost.IsOn(item), isOn => ExplorerMenuHost.Set(item, isOn));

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
    /// 下面「+ −」：「+」弹小框加名字（逗号隔开能一次加几个，结尾的「\」「/」去掉；检查在 Core TarArchives.SkipAdditions）。存法不变：还是那一行逗号隔开的字（导出、同步照认）。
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

        // 另外跳过的（mac CompressSkipPage）：一个框的列表，写错的那一条右边橙字说为什么不算；下面「+ −」，「+」弹一个小框加名字。
        // 名单没有先后，不能拖（mac 的 List 不能排序）；点一行再按「−」或 Delete 移除
        _content.Children.Add(SettingsUi.Section(T("另外跳过的")));
        var applied = TarArchives.SkipNames(settings.FinderCompressSkip).ToHashSet(StringComparer.Ordinal);
        var listName = T("另外跳过的");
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
            _content.Children.Add(SettingsUi.Row(new TextBlock { Text = T("还没有：点下面的「+」加一个名字"), Foreground = Theme.SecondaryText() }));
        }
        else
        {
            var list = ReorderableList(rows, listName, _ => { });
            list.CanDragItems = false;
            list.CanReorderItems = false;
            list.AllowDrop = false;
            _content.Children.Add(list);
        }

        // 「+」：一个小框（mac SkipNameForm 的 popover）——打字时就说哪里不对，Enter 或「添加」加进去、收起
        var box = new TextBox { PlaceholderText = T("比如 build、*.tmp") };
        AutomationProperties.SetName(box, T("名字"));
        var hint = T("* 代表任意几个字；几个名字用逗号隔开，一次加进去");
        var note = new TextBlock { Text = hint, TextWrapping = TextWrapping.Wrap, FontSize = Theme.FontSize("Kitty.FontSize.Label"), Foreground = Theme.SecondaryText() };
        var confirm = new Button { Content = T("添加"), Style = Theme.Style("AccentButtonStyle"), IsEnabled = false, HorizontalAlignment = HorizontalAlignment.Right };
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
        _content.Children.Add(ListEditBar(listName, add, T("移除所选的名字")));
        _content.Children.Add(SettingsUi.Footnote(
            T("* 代表任意几个字、? 代表一个字，比如 *.tmp 跳过所有 .tmp 文件；只认名字、不认路径，不分大小写。右键选中的那几样自己照压，只跳它们里面的。")));
    }
}
