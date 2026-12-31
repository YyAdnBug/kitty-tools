// 设置 › 启动器 › 命令和别名（PLAN-v18 L2 L3，mac LauncherCommandsSection / LauncherCommandsPage）：启动器页上一行「命令和别名 ›」，
// 点进来是一张「名称 / 别名 / 快捷键 / 启用」的表，两组——关键词命令（open、kill、ip、cb、fy、remind、currency…）、系统命令
// （lock、sleep…），组里按名字排；上面能搜、能只看开着的。最前面是我的脚本、自带的命令（PLAN-v18 第 6–8 批）。
// 别名就是在启动器里要打的那个词：改了旧词不再认，清空就只能按名字搜；和别的命令、网页搜索的关键词撞了那一格描橙框。
// 关掉 = 不出现在搜索、常用、收藏里，关键词也不认。只存改过的（Core LauncherCommandTable，跟着导出导入）。
// 快捷键那一列：同快捷键页的录制框（_recordingAction 带 cmd: 前缀），和全局快捷键、别的命令一起查重；按了直接跑（LauncherCommandKeys）。
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    private const string CommandPrefix = "cmd:";

    /// <summary>启动器页里点进去的子页：null = 启动器页本身，"commands" = 命令和别名，"web" = 网页搜索，"apps" = 应用，
    /// "scripts" = 脚本命令，"script-guide" = 怎么写脚本（PLAN-v28：和别的页的子页、「高级」同一个 _subpage）。</summary>
    private string? _launcherSubpage
    {
        get => _subpage is "commands" or "web" or "apps" or "scripts" or "script-guide" ? _subpage : null;
        set => SetSubpage("launcher", value);
    }
    private string _commandFilter = string.Empty;
    private bool _commandOnlyOn;
    private readonly Dictionary<string, TextBox> _aliasBoxes = new();

    private static bool IsCommand(string action) => action.StartsWith(CommandPrefix, StringComparison.Ordinal);

    private static string CommandId(string action) => action[CommandPrefix.Length..];

    /// <summary>启动器页上那一行：「命令和别名 ›」，小字写各有几条、关了几条（mac commandsSummary，REVIEW R93）。</summary>
    private void AddCommandsRow()
    {
        var settings = LauncherCommandKeys.Settings;
        var mine = LauncherCommandKeys.ScriptRows.ToList();
        var bundled = LauncherCommandKeys.BundledRows.ToList();
        var keyword = LauncherCommandTable.BuiltIns.ToList();
        var system = SystemCommands.Rows().ToList();
        var parts = new List<string>();
        if (mine.Count > 0)
        {
            parts.Add(T("{0} 个我的脚本", mine.Count));
        }

        if (bundled.Count > 0)
        {
            parts.Add(T("{0} 个自带的命令", bundled.Count));
        }

        parts.Add(T("{0} 个关键词命令", keyword.Count));
        parts.Add(T("{0} 个系统命令", system.Count));
        var closed = mine.Concat(bundled).Concat(keyword).Concat(system).Count(row => !settings.IsOn(row.Id));
        Anchor("launcher.commands", AddSubpageRow(T("命令和别名"), L10n.List(parts) + (closed > 0 ? T("，关了 {0} 个", closed) : string.Empty),
            () => OpenLauncherSubpage("commands")));
    }

    /// <summary>「命令和别名」表上面那排筛选（mac LauncherCommandsSection.Filter）：0 全部、1 我的脚本、2 自带的命令、3 内置。</summary>
    private int _commandGroup;

    /// <summary>
    /// 一行「标题 ›」：点了推进子页（L4：网页搜索、功能开关、命令和别名都这样收成一行；PLAN-v28 X1 行尾能写状态）。
    /// 行首 24 的彩色色块（设置焕新 A4）：推进到登记过的子页的用它的（SubpageLook），别的（「插件」）由 look 给。
    /// </summary>
    private Button AddSubpageRow(string title, string detail, Action open, SettingsSummary.RowValue? value = null, (string Family, string Glyph)? look = null)
    {
        // 子页里有新功能时推进行挂「新」（PLAN-v28 X10：新功能标记跟着行挪进子页）
        // title 是翻过的子页名（PLAN-v37）：按翻过的比
        var sub = SettingsIndex.Subpages.FirstOrDefault(subpage => subpage.Page == _currentPage && SettingsIndex.SubpageTitle(subpage.Page, subpage.Name) == title);
        var fresh = sub is not null && PlaceIsNew(_currentPage, sub.Name);
        var (family, glyph) = look ?? (sub is not null ? SubpageLook(sub.Page, sub.Name) : (FamilyForPage(_currentPage), Glyphs.ChevronRight));
        var button = SettingsUi.PushRow(title, detail, value?.Text, value?.Problem == true, open, fresh ? WhatsNew.Label : null,
            leading: PushTile(family, glyph));
        _content.Children.Add(button);
        return button;
    }

    /// <summary>截图自检：打开启动器 / 通用的子页（sub：commands、web、features；null = 页本身）。</summary>
    internal void OpenSubpageForProbe(string page, string? sub)
    {
        _serviceDetail = null;
        FlushDetail();
        _detail = null;
        _commandOnly = null;
        SetSubpage(page, sub);
        ShowPage(welcome: false, page);
        BuildPage(page);
        _scroll.UpdateLayout();
        _scroll.ChangeView(null, 0, null, disableAnimation: true);
    }

    /// <summary>
    /// 启动器 Ctrl+K「改别名…」（PLAN-v20 L2，mac LauncherCommandsSection.focus）：打开 命令和别名、只列那一条（上面一行「显示全部」），
    /// 光标放进它的别名框；动一下搜索框或筛选就回到全部（复查启动器 10，原来是整张表、滚到那一行描两秒）。
    /// </summary>
    public void FocusCommand(string id)
    {
        // 开着对话框时不推子页（PLAN-v29 E5，同 OpenReminder）
        if (HasOpenPopups())
        {
            return;
        }

        OpenLauncherSubpage("commands", id);
        _scroll.UpdateLayout();
        if (_aliasBoxes.TryGetValue(id, out var box))
        {
            box.Focus(FocusState.Programmatic);
            box.SelectAll();
        }
    }

    /// <summary>「改别名…」要的那一条：只列它（mac only）；null = 照筛选列全部。</summary>
    private string? _commandOnly;

    private void OpenLauncherSubpage(string? subpage, string? onlyCommand = null)
    {
        _launcherSubpage = subpage;
        _commandFilter = string.Empty;
        _commandOnly = onlyCommand;
        BuildPage("launcher");
    }

    /// <summary>
    /// 命令和别名（mac LauncherCommandsSection）：整张表一个框——搜索框一行，筛选（分段 + 「只看开着的」）一行，「改别名…」进来时
    /// 「只列出了「x」 显示全部」一行，一行列头「名称 / 别名 / 快捷键 / 启用」，各组名（12 半粗、三级字色）和各行，行间细线；
    /// 页脚平时一句，有别名撞了时换成说先后的那句（复查启动器 12、L964–L967）。
    /// 推进来时第一屏先建 8 行（「我的脚本」空着时那一组占两行，7 行），往下每批最多 5 行（PLAN-v53，mac LauncherCommandsPage）；筛选、查重总是用完整的表。
    /// </summary>
    private void BuildLauncherCommands()
    {
        // 表里右键的「在主界面显示」看不见：页头行尾 ⓘ 里说一句（mac）
        AddSubpageHeader("launcher", "commands", T("改在启动器里要打的词，关掉用不上的"), gated: false,
            trailing: SettingsUi.InfoButton(T("在主界面显示"), T("在表里右键一行，选「在主界面显示」：点托盘图标打开的主界面里多一格，点它就跑这条命令。")));

        var search = new TextBox { PlaceholderText = T("按名字或别名找"), Text = _commandFilter };
        AutomationProperties.SetName(search, T("搜索命令"));
        var onlyOn = new CheckBox { Content = T("只看开着的"), IsChecked = _commandOnlyOn, MinWidth = 0, VerticalAlignment = VerticalAlignment.Center };
        // 一排筛选（同 mac 的分段控件，英文用 mac 的短说法：Mine / Bundled / Built-in，复查启动器 9）；Fill 在下面定义，先占个位
        Action fill = () => { };
        var group = SettingsUi.Segmented(
            new[] { T("全部"), L10n.Id("launcher.commands.mine", "我的脚本"), L10n.Id("launcher.commands.bundled", "自带的命令"), L10n.Id("launcher.commands.builtIn", "内置") },
            _commandGroup, index =>
            {
                _commandGroup = index;
                _commandOnly = null;
                fill();
            }, T("只看哪一种命令"), nextFrame: true);
        group.VerticalAlignment = VerticalAlignment.Center;
        var filters = new Grid();
        filters.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        filters.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        filters.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        filters.Children.Add(group);
        Grid.SetColumn(onlyOn, 2);
        filters.Children.Add(onlyOn);

        var table = new StackPanel();
        var column = new StackPanel { Children = { CommandLine(search, line: false), CommandLine(filters), table } };
        _content.Children.Add(new Border
        {
            CornerRadius = Theme.Corner("Kitty.Corner.Card"),
            Background = SettingsUi.BoxBackground(),
            BorderBrush = Theme.Brush("Kitty.Hairline", Theme.Argb(20, 0, 0, 0)),
            BorderThickness = new Thickness(1),
            Child = column,
        });
        var footnote = (TextBlock)SettingsUi.Footnote(string.Empty);
        _commandFootnote = footnote;
        _content.Children.Add(footnote);
        var fillRound = 0;
        void Fill()
        {
            table.Children.Clear();
            _aliasBoxes.Clear();
            var settings = LauncherCommandKeys.Settings;
            var scripts = new Dictionary<string, ScriptCommand>(StringComparer.Ordinal);
            foreach (var script in ScriptLibrary.Scripts)
            {
                scripts.TryAdd(LauncherCommandKeys.ScriptId(script), script);
            }

            var filter = LauncherMatch.Fold(_commandFilter);
            bool Shown(LauncherBuiltIn row)
                => _commandOnly is { } only ? row.Id == only
                    : (!_commandOnlyOn || settings.IsOn(row.Id)) &&
                      (filter.Length == 0 || LauncherMatch.Fold(CommandSearchText(row)).Contains(filter, StringComparison.Ordinal) ||
                       (settings.Alias(row.Id, row.Keyword) ?? string.Empty).Contains(filter, StringComparison.Ordinal) ||
                       row.Keyword.Contains(filter, StringComparison.Ordinal) ||
                       (scripts.TryGetValue(row.Id, out var script) && !script.IsBundled &&
                        LauncherMatch.Fold(script.FileName).Contains(filter, StringComparison.Ordinal)));
            var groups = new[]
            {
                (T("我的脚本"), LauncherCommandKeys.ScriptRows, 1),
                (T("自带的命令"), LauncherCommandKeys.BundledRows, 2),
                (T("关键词命令"), LauncherCommandTable.BuiltIns.AsEnumerable(), 3),
                (T("系统命令"), SystemCommands.Rows(), 3),
            };
            var all = groups.SelectMany(entry => entry.Item2).ToList();
            if (_commandOnly is { } wanted && all.FirstOrDefault(row => row.Id == wanted) is { } focused)
            {
                // 「改别名…」进来的：只列这一条，上面一行「显示全部」（mac）
                var showAll = new Button { Content = T("显示全部") };
                showAll.Click += (_, _) =>
                {
                    _commandOnly = null;
                    Fill();
                };
                var onlyRow = new Grid();
                onlyRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                onlyRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                onlyRow.Children.Add(new TextBlock { Text = T("只列出了「{0}」", CommandTitle(focused)), Foreground = Theme.SecondaryText(), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
                Grid.SetColumn(showAll, 1);
                onlyRow.Children.Add(showAll);
                table.Children.Add(CommandLine(onlyRow));
            }
            else
            {
                _commandOnly = null;
            }

            table.Children.Add(CommandLine(CommandHeader()));
            var any = false;
            var emptyMine = false;
            var rowBuilders = new List<Action>();
            foreach (var (title, rows, kind) in groups)
            {
                if (_commandOnly is null && _commandGroup != 0 && _commandGroup != kind)
                {
                    continue;
                }

                var shown = rows.Where(Shown).OrderBy(CommandTitle, StringComparer.CurrentCulture).ToList();
                // 「我的脚本」是空的时候照样列这一组、一行「还没有自己的脚本 · 用例子新建」（mac LauncherCommandsSection，REVIEW R93）
                if (kind == 1 && shown.Count == 0 && !rows.Any() && _commandOnly is null && filter.Length == 0 && !_commandOnlyOn && SettingsService.Current.LauncherScripts)
                {
                    any = true;
                    emptyMine = true;
                    table.Children.Add(CommandLine(GroupTitle(title)));
                    var example = new Button { Content = T("用例子新建") };
                    example.Click += (_, _) => NewScriptExample();
                    var exampleRow = new Grid();
                    exampleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                    exampleRow.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    exampleRow.Children.Add(new TextBlock { Text = T("还没有自己的脚本"), Foreground = Theme.SecondaryText(), VerticalAlignment = VerticalAlignment.Center });
                    Grid.SetColumn(example, 1);
                    exampleRow.Children.Add(example);
                    table.Children.Add(CommandLine(exampleRow));
                    continue;
                }

                if (shown.Count == 0)
                {
                    continue;
                }

                any = true;
                foreach (var row in shown)
                {
                    rowBuilders.Add(() =>
                    {
                        if (ReferenceEquals(row, shown[0]))
                        {
                            table.Children.Add(CommandLine(GroupTitle(title)));
                        }

                        table.Children.Add(CommandRow(row, settings, scripts.GetValueOrDefault(row.Id)));
                    });
                }
            }

            if (!any)
            {
                // mac：没打字时「这里还没有」，打了字「没有找到「x」」
                var empty = string.IsNullOrWhiteSpace(_commandFilter) ? T("这里还没有") : T("没有找到「{0}」", _commandFilter.Trim());
                table.Children.Add(CommandLine(new TextBlock { Text = empty, Foreground = Theme.SecondaryText() }));
            }

            // 第一批当场建；后面的推进来时一批一批补（Later），筛选、录完快捷键重建时一次建全。补着的时候又筛了，这一轮剩下的不建了
            var round = ++fillRound;
            var next = 0;
            foreach (var count in SettingsBatches.Rows(rowBuilders.Count, emptyMine ? 7 : 8, 5))
            {
                var from = next;
                next += count;
                void Build()
                {
                    if (round != fillRound)
                    {
                        return;
                    }

                    foreach (var build in rowBuilders.GetRange(from, count))
                    {
                        build();
                    }

                    MarkAliasConflicts();
                }

                if (from == 0)
                {
                    Build();
                }
                else
                {
                    Later(Build);
                }
            }

            if (rowBuilders.Count == 0)
            {
                MarkAliasConflicts();
            }
        }

        search.TextChanged += (_, _) =>
        {
            if (search.Text == _commandFilter)
            {
                return;
            }

            _commandFilter = search.Text;
            _commandOnly = null;
            Fill();
        };
        onlyOn.Click += (_, _) =>
        {
            _commandOnlyOn = onlyOn.IsChecked == true;
            _commandOnly = null;
            Fill();
        };
        fill = Fill;
        Fill();

        static TextBlock GroupTitle(string title)
        {
            // 组名（mac 11 半粗三级字色 → Windows 12），读屏当小标题
            var text = new TextBlock { Text = title, FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = Theme.TertiaryText() };
            AutomationProperties.SetHeadingLevel(text, Microsoft.UI.Xaml.Automation.Peers.AutomationHeadingLevel.Level3);
            return text;
        }
    }

    /// <summary>「命令和别名」的页脚：有别名撞了时换成说先后的那句（MarkAliasConflicts 换）。</summary>
    private TextBlock? _commandFootnote;

    /// <summary>表里的一行（mac 分组表单的一行）：左右缩 12，上面一条发丝线（第一行不画）。</summary>
    private static Border CommandLine(UIElement child, bool line = true) => new()
    {
        Child = child,
        Margin = new Thickness(12, 0, 12, 0),
        Padding = new Thickness(0, 6, 0, 6),
        BorderBrush = Theme.Brush("Kitty.Hairline", Theme.Argb(20, 0, 0, 0)),
        BorderThickness = new Thickness(0, line ? 1 : 0, 0, 0),
    };

    private const double AliasWidth = 120;
    private const double CommandKeyWidth = 150;

    /// <summary>整张表一行列头（mac：名称 / 别名 / 快捷键 / 启用，11 半粗次要字色 → Windows 12）。</summary>
    private static Grid CommandHeader()
    {
        var header = CommandGrid();
        foreach (var (text, column) in new[] { (T("名称"), 0), (T("别名"), 1), (T("快捷键"), 2), (T("启用"), 3) })
        {
            var label = new TextBlock { Text = text, FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = Theme.SecondaryText() };
            if (column == 3)
            {
                label.HorizontalAlignment = HorizontalAlignment.Right;
            }

            Grid.SetColumn(label, column);
            header.Children.Add(label);
        }

        AutomationProperties.SetAccessibilityView(header, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        return header;
    }

    private static Grid CommandGrid()
    {
        var grid = new Grid { ColumnSpacing = 10 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(AliasWidth) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(CommandKeyWidth) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(48) });
        return grid;
    }

    /// <summary>
    /// 表里的一行（mac CommandRow）：20 的图标 + 名字（自己的脚本另有文件名小字；图标读不出来时下面一行橙字），别名框（撞了描橙框），
    /// 快捷键录制框，开关；关着的整行变淡、别名和快捷键照样能改（复查启动器 4）。录错、注册不上的原因写在下面。
    /// 右键：在主界面显示、（自己的脚本）在资源管理器中显示、编辑脚本、移到回收站。点自己的脚本的名字在资源管理器中显示。
    /// </summary>
    private Border CommandRow(LauncherBuiltIn row, LauncherCommandSettings settings, ScriptCommand? script)
    {
        var on = settings.IsOn(row.Id);
        var own = script is { IsBundled: false } ? script : null;
        var grid = CommandGrid();
        grid.Opacity = on ? 1 : 0.55;
        var iconProblem = new TextBlock { FontSize = 11, Foreground = Theme.Caution(), TextTrimming = TextTrimming.CharacterEllipsis, Visibility = Visibility.Collapsed };
        var title = new TextBlock { Text = CommandTitle(row), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        var titleLine = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, Children = { title } };
        if (own is not null)
        {
            titleLine.Children.Add(new TextBlock { Text = own.FileName, FontSize = 11, Foreground = Theme.SecondaryText(), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
        }

        var texts = new StackPanel { Spacing = 1, VerticalAlignment = VerticalAlignment.Center, Children = { titleLine, iconProblem } };
        var names = new Grid { ColumnSpacing = 10 };
        names.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        names.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var icon = CommandIcon(row, script, iconProblem);
        icon.VerticalAlignment = VerticalAlignment.Center;
        names.Children.Add(icon);
        Grid.SetColumn(texts, 1);
        names.Children.Add(texts);
        if (own is not null)
        {
            // 点脚本的名字在资源管理器中显示（mac 拍板 C3，悬停有提示）
            var ownPath = own.Path;
            ToolTipService.SetToolTip(texts, T("在资源管理器中显示"));
            texts.Tapped += (_, _) => LauncherOpeners.Reveal(ownPath);
        }

        grid.Children.Add(names);

        settings.Aliases.TryGetValue(row.Id, out var raw);
        var alias = new TextBox
        {
            Text = raw ?? row.Keyword,
            PlaceholderText = T("无"),
            VerticalAlignment = VerticalAlignment.Center,
            FontFamily = new FontFamily("Cascadia Mono, Consolas"),
        };
        AutomationProperties.SetName(alias, T("「{0}」的别名", CommandTitle(row)));
        // 输入框建好、排进页面后会补发一次 TextChanged：字没变就不存（四五十行，每行白存一遍整份设置）
        var shown = alias.Text;
        alias.TextChanged += (_, _) =>
        {
            if (alias.Text == shown)
            {
                return;
            }

            shown = alias.Text;
            var current = LauncherCommandKeys.Settings.WithAlias(row.Id, alias.Text, row.Keyword);
            StoreCommands(current);
            MarkAliasConflicts();
        };
        _aliasBoxes[row.Id] = alias;
        Grid.SetColumn(alias, 1);
        grid.Children.Add(alias);

        var action = CommandPrefix + row.Id;
        var key = new Button
        {
            MinHeight = 32,
            Padding = new Thickness(8, 2, 8, 2),
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
        };
        _hotKeyBoxes[action] = key;
        ShowBinding(key, action);
        key.Click += (_, _) =>
        {
            if (_recordingAction != action)
            {
                BeginRecording(action);
            }
        };
        key.LostFocus += (_, _) =>
        {
            if (_recordingAction == action)
            {
                StopRecording(action, null);
            }
        };
        var clear = new MenuFlyoutItem { Text = T("清除快捷键"), IsEnabled = CommandHotKey(row.Id) is not null };
        clear.Click += (_, _) => ClearHotKey(action);
        key.ContextFlyout = new MenuFlyout { Items = { clear } };
        Grid.SetColumn(key, 2);
        grid.Children.Add(key);

        var toggle = SettingsUi.Toggle(on, isOn =>
        {
            StoreCommands(LauncherCommandKeys.Settings.WithOn(row.Id, isOn));
            grid.Opacity = isOn ? 1 : 0.55;
        }, T("启用「{0}」", CommandTitle(row)));
        toggle.HorizontalAlignment = HorizontalAlignment.Right;
        Grid.SetColumn(toggle, 3);
        grid.Children.Add(toggle);

        var problem = new TextBlock { FontSize = 11, Foreground = Theme.Caution(), TextWrapping = TextWrapping.Wrap, HorizontalAlignment = HorizontalAlignment.Right, Visibility = Visibility.Collapsed };
        var body = new StackPanel { Spacing = 4 };
        body.Children.Add(grid);
        // 橙字和「改给这个」靠右排一行，间距 8（mac LauncherCommandsSection）
        var problemLine = new Grid();
        problemLine.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        problemLine.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        problemLine.Children.Add(problem);
        body.Children.Add(problemLine);
        var card = CommandLine(body);
        card.Tag = "command:" + row.Id;
        card.ContextFlyout = CommandMenu(row, own);
        _hotKeyCards[action] = card;
        _commandProblems[action] = problem;
        if (ShellRuntime.Instance?.HotKeys.FailureFor(action) is { } failure)
        {
            _page.FailedKeys.Add(action);
            problem.Text = failure;
            problem.Visibility = Visibility.Visible;
        }

        return card;
    }

    /// <summary>
    /// 一行的右键菜单（mac CommandRow.contextMenu）：在主界面显示（勾），自己的脚本另有 在资源管理器中显示、编辑脚本、移到回收站（危险色，
    /// 顶部提示带「撤销」放回原处）。mac 自带脚本的「复制一份到我的脚本」Windows 没有：自带的命令是 C# 写的，没有脚本文件可复制。
    /// </summary>
    private MenuFlyout CommandMenu(LauncherBuiltIn row, ScriptCommand? mine)
    {
        var menu = new MenuFlyout();
        var pinned = new ToggleMenuFlyoutItem
        {
            Text = T("在主界面显示"),
            IsChecked = HomeLayout.PinnedCommands(SettingsService.Current.HomeCommands).Contains(row.Id),
        };
        pinned.Click += (_, _) =>
        {
            SettingsService.Current.HomeCommands = HomeLayout.SetPinned(SettingsService.Current.HomeCommands, row.Id, pinned.IsChecked);
            SettingsService.Save();
        };
        menu.Items.Add(pinned);
        if (mine is not { } own)
        {
            return menu;
        }

        menu.Items.Add(new MenuFlyoutSeparator());
        var reveal = new MenuFlyoutItem { Text = T("在资源管理器中显示") };
        reveal.Click += (_, _) => LauncherOpeners.Reveal(own.Path);
        menu.Items.Add(reveal);
        var edit = new MenuFlyoutItem { Text = T("编辑脚本") };
        edit.Click += (_, _) => ScriptLibrary.Edit(own.Path);
        menu.Items.Add(edit);
        menu.Items.Add(new MenuFlyoutSeparator());
        var recycle = new MenuFlyoutItem { Text = T("移到回收站"), Foreground = Theme.Critical() };
        recycle.Click += (_, _) =>
        {
            if (LauncherOpeners.Recycle(own.Path, out var recycled) is { } error)
            {
                NoticeHost.Show(T("没能移到回收站"), error, NoticeTone.Error);
                return;
            }

            ScriptLibrary.Refresh();
            // 顶部提示带「撤销」挪回原处（mac 第五轮体检 U5①，同启动器的「移到回收站」）；找不到回收站里那一项时只说能在回收站里还原
            var undo = Array.Empty<NoticeAction>();
            if (recycled is { } item)
            {
                undo =
                [
                    new NoticeAction(T("撤销"), () =>
                    {
                        if (LauncherOpeners.PutBack(item) is { } problem)
                        {
                            NoticeHost.Show(T("没能放回「{0}」", own.Title), problem, NoticeTone.Warning);
                        }

                        ScriptLibrary.Refresh();
                    }),
                ];
            }

            NoticeHost.ShowWith(T("已移到回收站「{0}」", own.Title), undo.Length == 0 ? T("在回收站里能还原") : string.Empty, NoticeTone.Success, Glyphs.Delete, null, undo);
        };
        menu.Items.Add(recycle);
        return menu;
    }

    /// <summary>
    /// 一行的图标（mac CommandRow.icon / ScriptIconView）：脚本头部 icon 写的图片（线程池里读）或表情，别的是 20 的色块；
    /// 图片读不出来、网址图标下不下来时名字下面一行橙字原因（mac iconProblem，B2）。网址图标和启动器同一份缓存（ScriptIcons）。
    /// </summary>
    private static FrameworkElement CommandIcon(LauncherBuiltIn row, ScriptCommand? script, TextBlock problem)
    {
        var slot = new Grid { Width = 20, Height = 20 };
        slot.Children.Add(KindTile.Create("launcher", row.Glyph, 20));
        if (script is null)
        {
            return slot;
        }

        var icon = ScriptLibrary.IconFor(script);
        if (icon is ScriptIcon.Emoji emoji)
        {
            slot.Children.Clear();
            slot.Children.Add(new TextBlock { Text = emoji.Text, FontSize = 20 * 0.8, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
        }

        if (icon is ScriptIcon.Remote remote)
        {
            Remote();

            void Remote()
            {
                Draw(ScriptIcons.Remote(remote.Url, Remote));
                Explain(ScriptIcons.Failure(remote.Url));
            }
        }

        var images = new[] { script.Icon, script.IconDark }.OfType<ScriptIcon.Image>().Select(image => image.Path).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        if (images.Count == 0)
        {
            return slot;
        }

        var shown = (icon as ScriptIcon.Image)?.Path;
        _ = LoadAsync();
        return slot;

        void Draw(byte[]? bytes)
        {
            if (bytes is { Length: > 0 })
            {
                slot.Children.Clear();
                slot.Children.Add(new Image { Width = 20, Height = 20, Stretch = Stretch.Uniform, Source = IconSource(bytes) });
            }
        }

        async Task LoadAsync()
        {
            // 脚本文件夹可能在网络盘上：读文件在线程池里（同 ScriptLibrary）
            var (bytes, failure) = await Task.Run(() => ReadScriptImages(shown, images));
            Draw(bytes);
            Explain(failure);
        }

        void Explain(string? failure)
        {
            if (failure is not null)
            {
                problem.Text = failure;
                problem.Visibility = Visibility.Visible;
            }
        }
    }

    /// <summary>脚本头部写的几张图（亮 / 暗）：读出要画的那张；有不在的、太大的给一句原因（同启动器 ScriptLibrary.ImageBytes 的 1 MB）。</summary>
    private static (byte[]? Bytes, string? Failure) ReadScriptImages(string? shown, IReadOnlyList<string> paths)
    {
        byte[]? bytes = null;
        string? failure = null;
        foreach (var path in paths)
        {
            try
            {
                var info = new FileInfo(path);
                if (!info.Exists)
                {
                    failure ??= T("图标找不到：{0}", info.Name);
                }
                else if (info.Length > 1024 * 1024)
                {
                    failure ??= T("图标太大（最多 1 MB）");
                }
                else if (string.Equals(path, shown, StringComparison.OrdinalIgnoreCase))
                {
                    bytes = File.ReadAllBytes(path);
                    if (!ScriptIconCache.IsImage(bytes))
                    {
                        (bytes, failure) = (null, failure ?? T("图标不是图片"));
                    }
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                failure ??= T("图标找不到：{0}", Path.GetFileName(path));
            }
        }

        return (bytes, failure);
    }

    /// <summary>每条命令那一行下面的橙字（录错、注册不上的原因）。</summary>
    private readonly Dictionary<string, TextBlock> _commandProblems = new();

    private void SetCommandMessage(string action, string? message)
    {
        if (_commandProblems.TryGetValue(action, out var problem))
        {
            var text = message ?? ShellRuntime.Instance?.HotKeys.FailureFor(action);
            problem.Text = text ?? string.Empty;
            problem.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
            if (problem.Parent is Panel line)
            {
                SettingsUi.SetReassign(line, _reassign is { } offer && offer.Action == action ? offer.Take : null);
            }
        }

        Announce(action, message);
    }

    /// <summary>这条命令的快捷键，界面上的写法（存的是 HotKeyRules.Format 那种，方向键是 Left 这些字）；没设是 null。</summary>
    private static string? CommandHotKey(string id)
        => SettingsService.Current.LauncherCommandHotKeys is not { } keys || !keys.TryGetValue(id, out var text) || text.Length == 0 ? null
            : HotKeyRules.TryParse(text, out var key, out var modifiers) ? HotKeyRules.Display(key, modifiers)
            : text;

    private static void StoreCommands(LauncherCommandSettings settings)
    {
        SettingsService.Current.LauncherCommandAliases = settings.Aliases.Count == 0 ? null : new Dictionary<string, string>(settings.Aliases);
        SettingsService.Current.LauncherCommandsOff = settings.Off.Count == 0 ? null : settings.Off.OrderBy(id => id, StringComparer.Ordinal).ToList();
        SettingsService.Save();
    }

    /// <summary>别名和别的命令、网页搜索的关键词、应用别名（PLAN-v26 L5）撞了：那一格描橙框。</summary>
    private void MarkAliasConflicts()
    {
        var settings = LauncherCommandKeys.Settings;
        var engines = (SettingsService.Current.LauncherSearchEngines ?? WebSearch.Defaults()).Select(engine => engine.Keyword);
        var conflicts = LauncherCommandTable.Conflicts(
            LauncherCommandKeys.Rows.Where(row => settings.IsOn(row.Id)).Select(row => (row.Id, settings.Alias(row.Id, row.Keyword))), engines,
            // 一个应用能起几个别名（PLAN-v27 B5）：按词比，不按整段原文
            SettingsService.Current.LauncherAppAliases?.Values.SelectMany(text => AppAliases.Words(text)));
        foreach (var (id, box) in _aliasBoxes)
        {
            if (conflicts.Contains(id))
            {
                box.BorderBrush = Theme.Caution();
                ToolTipService.SetToolTip(box, T("和别的命令、网页搜索的关键词或应用别名撞了"));
                // 橙框读屏看不见（mac accessibilityValue）
                AutomationProperties.SetHelpText(box, T("和别的命令、网页搜索的关键词或应用别名撞了"));
            }
            else
            {
                box.ClearValue(Control.BorderBrushProperty);
                ToolTipService.SetToolTip(box, null);
                AutomationProperties.SetHelpText(box, string.Empty);
            }
        }

        // 页脚照 mac：列着的行里有撞了的就换成说先后的那句（复查 L967）
        if (_commandFootnote is { } footnote)
        {
            footnote.Text = _aliasBoxes.Keys.Any(conflicts.Contains)
                ? T("描了橙框的别名重复了（也算网页搜索的关键词和应用别名）：只打这个词时脚本排第一；后面接了空格和文字时，内置命令先认，其次脚本，网页搜索最后。改一个吧。")
                : T("别名就是在启动器里要打的那个词，改了以后原来的词不再认；清空就只能按名字搜。关掉的不出现在搜索里。");
        }
    }

    /// <summary>录下一条命令的快捷键：规矩同全局快捷键，另外不能和全局快捷键、别的命令一样。</summary>
    private void RecordCommandKey(string action, uint key, HotKeyModifiers modifiers)
    {
        var validation = HotKeyRules.Validate(key, modifiers);
        if (!validation.Ok)
        {
            SetHotKeyMessage(action, validation.Reason ?? T("这个组合不能用"));
            return;
        }

        if (HotKeyRules.IsDoubleTap(key, modifiers))
        {
            SetHotKeyMessage(action, T("命令的快捷键不能是连按两下"));
            return;
        }

        var text = HotKeyRules.Format(key, modifiers);
        var id = CommandId(action);
        // 和全局动作（关着的功能也算）、和别的命令重复（PLAN-v23 H3，mac saveCommand）
        if (HotKeyConflicts.ForCommand(id, key, modifiers, GlobalOwners(), LauncherCommandKeys.Owners()) is { } conflict)
        {
            SetHotKeyConflict(action, conflict, () => RecordCommandKey(action, key, modifiers));
            return;
        }

        var keys = new Dictionary<string, string>(SettingsService.Current.LauncherCommandHotKeys ?? new Dictionary<string, string>()) { [id] = text };
        SettingsService.Current.LauncherCommandHotKeys = keys;
        SettingsService.Save();
        _recordingAction = null;
        RebuildKeepingRecorder(action);
    }

    /// <summary>清掉一条命令存着的键（没设过返回 false）；存盘、重新注册由调用方做。</summary>
    private static bool DropCommandKey(string id)
    {
        if (SettingsService.Current.LauncherCommandHotKeys is not { } keys || !keys.Remove(id))
        {
            return false;
        }

        SettingsService.Current.LauncherCommandHotKeys = keys.Count == 0 ? null : keys;
        return true;
    }

    private void ClearCommandKey(string action)
    {
        if (DropCommandKey(CommandId(action)))
        {
            SettingsService.Save();
            ShellRuntime.Instance?.HotKeys.RegisterAll(SettingsService.Current);
        }

        BuildPage(_currentPage);
    }

    /// <summary>
    /// 命令的名字（PLAN-v37，同 C 的主界面格子 HomeTiles）：关键词命令、系统命令存中文、显示时翻；脚本的标题是脚本自己写的
    /// （自带的已经按界面语言给了），原样。
    /// </summary>
    private static string CommandTitle(LauncherBuiltIn row) => IsScriptRow(row) ? row.Title : T(row.Title);

    /// <summary>筛选认的字：关键词 / 系统命令拿中文原文 + 当前语言 + 英文（C 的 L10n.SearchText），脚本只认它的标题。</summary>
    private static string CommandSearchText(LauncherBuiltIn row) => IsScriptRow(row) ? row.Title : L10n.SearchText(row.Title);

    private static bool IsScriptRow(LauncherBuiltIn row) => row.Id.StartsWith("script:", StringComparison.Ordinal);
}
