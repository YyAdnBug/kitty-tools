// 设置 › 启动器 › 应用（PLAN-v18 L5 + §6 A3 A4 A5，D10「同一页」）：三块——
// 应用别名（PLAN-v27 B6 起照 mac 列出装着的应用、每行一个别名框，能起几个别名；输完整的别名时它排第一；
// 键是 aumid: / exe:，App 更新、快捷方式挪位置照样认）；
// 应用文件夹（「把运行过的程序也列出来」开关 + 用户加的文件夹和单个程序，文件夹往下扫两层；不在了的灰着写「找不到」，不删）；
// 隐藏的应用（启动器里「从启动器里隐藏」的，能恢复）。改了文件夹 / 隐藏 / 开关就重扫应用。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    /// <summary>应用别名那一块的筛选框（截图自检用，FilterAppsForProbe）。</summary>
    private TextBox? _appsFilterForProbe;

    /// <summary>
    /// 启动器页「应用」那一行的小字（mac aliasesDetail：没起别名时「用顺手的名字搜索应用」，起了「已为 N 个应用设置别名」）；
    /// Windows 这一页另有文件夹和隐藏的应用，有就接在后面。行尾不再重复写别名数（复查启动器 5）。
    /// </summary>
    private static string AppsSummary(Settings settings)
    {
        var parts = new List<string>();
        if (settings.LauncherAppAliases is { Count: > 0 } aliases)
        {
            parts.Add(T("已为 {0} 个应用设置别名", aliases.Count));
        }

        if (settings.LauncherAppFolders is { Count: > 0 } folders)
        {
            parts.Add(T("{0} 个文件夹或程序", folders.Count));
        }

        if (settings.LauncherHiddenApps is { Count: > 0 } hidden)
        {
            parts.Add(T("隐藏了 {0} 个", hidden.Count));
        }

        return parts.Count == 0 ? T("用顺手的名字搜索应用") : string.Join(L10n.Id("list.separator", "，"), parts);
    }

    private void BuildLauncherApps()
    {
        var settings = SettingsService.Current;
        // 页头那一句照 mac AppAliasesPage（这一页最先是别名）
        AddSubpageHeader("launcher", "apps", T("给应用起个顺手的名字，在启动器里输入就能找到"), gated: false);
        var apps = AppCatalog.Instance?.Apps ?? Array.Empty<LauncherItem>();

        // ---- 应用别名（PLAN-v27 B6，照 mac AppAliasesPage）：列出装着的应用，每行一个别名框；上面的框按名字或别名筛。
        // 以前是一个搜索框，打了字才在下拉里出几个、点 + 没反应（「应用别名不列出装的应用」）。
        // 行多（几百个）：先出第一屏 12 行，剩下的空闲时 8 个一批往下补（数同 mac 2027-01-01，原来 40 行一批，一批要卡一下）；筛选只换显隐，不重建。
        // 行首 20 的应用图标用扫描时取好的那张（IconData，没有就不画，同 mac）。ponytail: 不虚拟化；上千个应用嫌慢再换 ItemsRepeater。
        _content.Children.Add(SettingsUi.Section(T("应用别名")));
        var aliases = new Dictionary<string, string>(settings.LauncherAppAliases ?? new Dictionary<string, string>());
        void Store()
        {
            var kept = aliases.Where(pair => AppAliases.Words(pair.Value).Count > 0).ToDictionary(pair => pair.Key, pair => pair.Value);
            settings.LauncherAppAliases = kept.Count == 0 ? null : kept;
            SettingsService.Save();
        }

        // 同一个键（同一个 exe 的开始菜单、桌面两个快捷方式）只列一行；起过别名、这台电脑上没有的排最前面，能清掉
        var installed = apps.Where(app => app.Kind == LauncherKind.App && app.AliasKey is not null)
            .GroupBy(app => app.AliasKey!)
            .Select(group => group.First())
            .OrderBy(app => app.Title, StringComparer.CurrentCulture)
            .ToList();
        // 应用还没读出来时不列「这台电脑上没有」（没得比）；别名都还在设置里，读完重画这一页
        var missing = installed.Count == 0 ? new List<string>() : aliases.Keys.Where(key => installed.All(app => app.AliasKey != key)).ToList();
        var filter = new TextBox { PlaceholderText = T("按应用名或别名找") };
        AutomationProperties.SetName(filter, T("搜索应用"));
        _appsFilterForProbe = filter;
        // 搜索框在框里一行，页脚照 mac（复查 L926）
        _content.Children.Add(SettingsUi.Row(filter));
        _content.Children.Add(SettingsUi.Footnote(T("多个别名用逗号隔开，例如 wx, 聊天。原来的应用名仍可搜索，清空即可移除别名。")));
        var hairline = Theme.Brush("Kitty.Hairline", Theme.Argb(20, 0, 0, 0));
        var list = new StackPanel();
        var empty = new TextBlock { Foreground = Theme.SecondaryText(), Margin = new Thickness(12, 8, 12, 8), TextWrapping = TextWrapping.Wrap };
        list.Children.Add(empty);
        // 「应用 / 别名」列头（mac AppAliasesPage，复查 L927）：有行时才出
        var columns = new Grid { ColumnSpacing = 10, Margin = new Thickness(12, 6, 12, 4) };
        columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        columns.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
        var appColumn = new TextBlock { Text = T("应用"), FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = Theme.SecondaryText() };
        var aliasColumn = new TextBlock { Text = T("别名"), FontSize = 12, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Foreground = Theme.SecondaryText() };
        Grid.SetColumn(aliasColumn, 1);
        columns.Children.Add(appColumn);
        columns.Children.Add(aliasColumn);
        AutomationProperties.SetAccessibilityView(columns, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        list.Children.Add(columns);
        var rows = new List<(LauncherItem? App, string Key, FrameworkElement Row)>();

        bool Shows(LauncherItem? app, string key)
        {
            var query = LauncherMatch.Fold(filter.Text.Trim());
            return query.Length == 0 ||
                   (app is not null && LauncherMatch.Score(query, app) > 0) ||
                   LauncherMatch.Fold(aliases.GetValueOrDefault(key) ?? string.Empty).Contains(query, StringComparison.Ordinal);
        }

        void UpdateEmpty()
        {
            var any = missing.Any(key => Shows(null, key)) || installed.Any(app => Shows(app, app.AliasKey!));
            empty.Text = installed.Count == 0
                ? AppCatalog.Instance?.HasScanned == false ? T("正在读取应用…") : T("没有找到装着的应用")
                : any ? string.Empty : T("没有匹配的应用，试试别的名字或别名");
            empty.Visibility = empty.Text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
            columns.Visibility = empty.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        }

        FrameworkElement Row(LauncherItem? app, string key)
        {
            var row = new Grid { ColumnSpacing = 10 };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(220) });
            var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var title = new TextBlock { Text = app?.Title ?? T("（这台电脑上没有）"), TextTrimming = TextTrimming.CharacterEllipsis };
            if (app is null)
            {
                title.Foreground = Theme.SecondaryText();
            }

            names.Children.Add(title);
            // 同一个 exe、参数不同的那几个，键是「exe:路径|参数」：显示成命令行的样子（路径 空格 参数）
            var place = key.StartsWith("aumid:", StringComparison.Ordinal) ? T("商店应用") : key[4..].Replace('|', ' ');
            names.Children.Add(new TextBlock { Text = place, FontSize = 11, Foreground = Theme.SecondaryText(), TextTrimming = TextTrimming.CharacterEllipsis });
            ToolTipService.SetToolTip(names, app?.Target ?? key);
            FrameworkElement lead = names;
            if (app?.IconData is { Length: > 0 } icon)
            {
                // 行首 20 的应用图标（mac AppAliasesPage，复查 L928）
                var image = new Image { Width = 20, Height = 20, Stretch = Microsoft.UI.Xaml.Media.Stretch.Uniform, Source = IconSource(icon), VerticalAlignment = VerticalAlignment.Center };
                AutomationProperties.SetAccessibilityView(image, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
                // Grid 不用横排 StackPanel：横排里字不截断
                var both = new Grid { ColumnSpacing = 8 };
                both.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                both.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                Grid.SetColumn(names, 1);
                both.Children.Add(image);
                both.Children.Add(names);
                lead = both;
            }

            row.Children.Add(lead);
            var alias = new TextBox
            {
                Text = aliases.GetValueOrDefault(key) ?? string.Empty,
                PlaceholderText = T("添加别名"),
                MaxLength = AppAliases.EntryLimit,
                VerticalAlignment = VerticalAlignment.Center,
            };
            AutomationProperties.SetName(alias, T("「{0}」的别名", app?.Title ?? key));
            // 建好后补发的那一次不算（同命令和别名）
            var shown = alias.Text;
            alias.TextChanged += (_, _) =>
            {
                if (alias.Text == shown)
                {
                    return;
                }

                shown = alias.Text;
                aliases[key] = alias.Text;
                Store();
            };
            Grid.SetColumn(alias, 1);
            row.Children.Add(alias);
            // 行间一条发丝线，左右缩到内边距（mac 分组表单的行间线，复查 L930）
            var cell = new Border
            {
                Child = row,
                Padding = new Thickness(0, 6, 0, 6),
                Margin = new Thickness(12, 0, 12, 0),
                BorderBrush = hairline,
                BorderThickness = new Thickness(0, 1, 0, 0),
                Visibility = Shows(app, key) ? Visibility.Visible : Visibility.Collapsed,
            };
            return cell;
        }

        var pending = missing.Select(key => ((LauncherItem?)null, key))
            .Concat(installed.Select(app => ((LauncherItem?)app, app.AliasKey!)))
            .ToList();
        var next = 0;
        // 第一批建好、全部补完各用了多久（R115 第 5 步）
        var built = System.Diagnostics.Stopwatch.StartNew();
        void More()
        {
            // 换了页（行所在的卡片不在页上了）就不补了
            if (list.XamlRoot is null && next > 0)
            {
                return;
            }

            var first = next == 0;
            for (var count = 0; count < (first ? 12 : 8) && next < pending.Count; count++, next++)
            {
                var (app, key) = pending[next];
                var row = Row(app, key);
                rows.Add((app, key, row));
                list.Children.Add(row);
            }

            if (first || next == pending.Count)
            {
                Log.Info($"settings.apps-rows {(next == pending.Count ? "all" : "first")}={built.ElapsedMilliseconds}ms rows={next}/{pending.Count}");
            }

            if (next < pending.Count)
            {
                DispatcherQueue.TryEnqueue(Microsoft.UI.Dispatching.DispatcherQueuePriority.Low, More);
            }
        }

        filter.TextChanged += (_, _) =>
        {
            foreach (var (app, key, row) in rows)
            {
                row.Visibility = Shows(app, key) ? Visibility.Visible : Visibility.Collapsed;
            }

            UpdateEmpty();
        };
        UpdateEmpty();
        More();
        // 列表框同分组框（BoxBackground、发丝线外框），页脚照 mac（复查 L929、L930）
        _content.Children.Add(new Border
        {
            CornerRadius = Theme.Corner("Kitty.Corner.Card"),
            Background = SettingsUi.BoxBackground(),
            BorderBrush = hairline,
            BorderThickness = new Thickness(1),
            Padding = new Thickness(0, 0, 0, 2),
            Child = list,
        });
        _content.Children.Add(SettingsUi.Footnote(T("完整输入别名时优先显示对应应用；多个应用用了同一别名时按使用习惯排序。带参数的命令仍按命令处理。每个应用最多 256 字。")));

        // 还没扫过（刚装、第一次开）：扫完重画这一页；扫过的照旧用手上这份，顺手看要不要重扫（下次进来用新的）
        if (AppCatalog.Instance is { } catalog)
        {
            if (installed.Count == 0)
            {
                void Reload() => BuildPage("launcher");
                catalog.Changed += Reload;
                _pageStops.Add(() => catalog.Changed -= Reload);
            }

            catalog.RefreshIfStale();
        }

        // ---- 应用文件夹
        _content.Children.Add(SettingsUi.Section(T("应用文件夹")));
        AddToggle(T("把运行过的程序也列出来"), T("双击运行过的便携软件也能搜到"),
            settings.LauncherRecentPrograms, isOn =>
            {
                settings.LauncherRecentPrograms = isOn;
                SettingsService.Save();
                AppCatalog.Instance?.Rescan();
            }, T("在资源管理器里双击运行过的程序也列进来；读的是 Windows 记的运行记录，只在这台电脑上。"));
        var folders = settings.LauncherAppFolders ?? new List<string>();
        var folderList = new StackPanel { Spacing = 2 };
        if (folders.Count == 0)
        {
            folderList.Children.Add(new TextBlock { Text = T("还没有加文件夹或程序"), Foreground = Theme.SecondaryText(), Margin = new Thickness(4) });
        }

        void StoreFolders(List<string> updated)
        {
            settings.LauncherAppFolders = updated.Count == 0 ? null : updated;
            SettingsService.Save();
            AppCatalog.Instance?.Rescan();
            BuildPage("launcher");
        }

        foreach (var path in folders.ToList())
        {
            var row = new Grid { ColumnSpacing = 10, Padding = new Thickness(8, 4, 4, 4) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var pathText = new TextBlock { Text = path, TextTrimming = TextTrimming.CharacterEllipsis };
            names.Children.Add(pathText);
            // 先按名字猜着写，在不在放到后台看：加的可能在断开了的网络盘上，在界面线程上问一次要卡十几秒
            var kind = new TextBlock
            {
                Text = Path.GetExtension(path).ToLowerInvariant() is ".exe" or ".lnk" ? T("单个程序") : T("文件夹（往下两层）"),
                FontSize = 11,
                Foreground = Theme.SecondaryText(),
            };
            names.Children.Add(kind);
            _ = CheckAsync(path, pathText, kind);
            row.Children.Add(names);
            var remove = new Button { Content = T("移除"), Padding = new Thickness(10, 2, 10, 2), VerticalAlignment = VerticalAlignment.Center };
            var target = path;
            remove.Click += (_, _) => StoreFolders(folders.Where(item => !string.Equals(item, target, StringComparison.OrdinalIgnoreCase)).ToList());
            Grid.SetColumn(remove, 1);
            row.Children.Add(remove);
            folderList.Children.Add(row);
        }

        static async Task CheckAsync(string path, TextBlock pathText, TextBlock kind)
        {
            var (folder, file) = await Task.Run(() => (Directory.Exists(path), File.Exists(path)));
            if (!folder && !file)
            {
                pathText.Foreground = Theme.SecondaryText();
            }

            kind.Text = file ? T("单个程序") : folder ? T("文件夹（往下两层）") : T("找不到");
        }

        _content.Children.Add(new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(6), Background = Theme.CardBackground(), Child = folderList });
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var addFolder = new Button { Content = T("添加文件夹…") };
        addFolder.Click += async (_, _) =>
        {
            var picker = new FolderPicker(AppWindow.Id);
            if (await picker.PickSingleFolderAsync() is { Path: { Length: > 0 } chosen } &&
                !folders.Contains(chosen, StringComparer.OrdinalIgnoreCase))
            {
                StoreFolders(folders.Append(chosen).ToList());
            }
        };
        var addProgram = new Button { Content = T("添加程序…") };
        addProgram.Click += async (_, _) =>
        {
            var picker = new FileOpenPicker(AppWindow.Id);
            picker.FileTypeFilter.Add(".exe");
            picker.FileTypeFilter.Add(".lnk");
            if (await picker.PickSingleFileAsync() is { Path: { Length: > 0 } chosen } &&
                !folders.Contains(chosen, StringComparer.OrdinalIgnoreCase))
            {
                StoreFolders(folders.Append(chosen).ToList());
            }
        };
        buttons.Children.Add(addFolder);
        buttons.Children.Add(addProgram);
        _content.Children.Add(buttons);
        _content.Children.Add(SettingsUi.Footnote(T("便携软件放在哪就加哪个文件夹（往下扫两层，每个文件夹最多 500 个）；卸载、安装、更新这类程序不收。")));

        // ---- 隐藏的应用
        _content.Children.Add(SettingsUi.Section(T("隐藏的应用")));
        var hidden = settings.LauncherHiddenApps ?? new List<string>();
        var hiddenList = new StackPanel { Spacing = 2 };
        if (hidden.Count == 0)
        {
            hiddenList.Children.Add(new TextBlock { Text = T("没有隐藏的应用（启动器里 Ctrl+K「从启动器里隐藏」）"), Foreground = Theme.SecondaryText(), Margin = new Thickness(4) });
        }

        foreach (var target in hidden.ToList())
        {
            var row = new Grid { ColumnSpacing = 10, Padding = new Thickness(8, 4, 4, 4) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var name = target.StartsWith(@"shell:AppsFolder\", StringComparison.OrdinalIgnoreCase)
                ? target[@"shell:AppsFolder\".Length..]
                : Path.GetFileNameWithoutExtension(target);
            var names = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            names.Children.Add(new TextBlock { Text = name, TextTrimming = TextTrimming.CharacterEllipsis });
            names.Children.Add(new TextBlock { Text = target, FontSize = 11, Foreground = Theme.SecondaryText(), TextTrimming = TextTrimming.CharacterEllipsis });
            row.Children.Add(names);
            var restore = new Button { Content = T("恢复"), Padding = new Thickness(10, 2, 10, 2), VerticalAlignment = VerticalAlignment.Center };
            var current = target;
            restore.Click += (_, _) =>
            {
                var updated = hidden.Where(item => !string.Equals(item, current, StringComparison.OrdinalIgnoreCase)).ToList();
                settings.LauncherHiddenApps = updated.Count == 0 ? null : updated;
                SettingsService.Save();
                AppCatalog.Instance?.Rescan();
                BuildPage("launcher");
            };
            Grid.SetColumn(restore, 1);
            row.Children.Add(restore);
            hiddenList.Children.Add(row);
        }

        _content.Children.Add(new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(6), Background = Theme.CardBackground(), Child = hiddenList });
    }
}
