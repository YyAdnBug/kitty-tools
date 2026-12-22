// 设置 › 启动器 ›「搜索范围」（PLAN-v49 L2，照 mac Settings/FileScopePage.swift，issue #107）：文件搜索（open / find / 空格开头）除了建了索引的位置，
// 另外搜哪些文件夹——外接盘、网络盘、没让系统索引的盘。启动器页「文件搜索」一组里一行推进行，点进来是一张列表：盘 / 文件夹的符号、名字、路径，
// 那块盘没接上时路径后面写「（未连接）」（开着这一页时每两秒看一眼盘符表，插上、拔掉当场变），「＋」从「此电脑」选（能多选），「−」或 Delete 移除。
// 名单只留在这台电脑（SettingsService.LauncherFileFolders，不进导出、不进同步）；行里不碰盘，搜的那一边在 Launcher/LookupServices.cs。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    private const string FileScopeSub = "fileScope";

    /// <summary>启动器页「文件搜索」一组最后那行「搜索范围 ›」。</summary>
    private void AddFileScopeRow()
        => Anchor("launcher.fileScope", AddSubpageRow(T("搜索范围"), string.Empty, () => OpenSubpage("launcher", FileScopeSub),
            new SettingsSummary.RowValue(FileScopeStatus(FileSearch.Folders().Count))));

    /// <summary>页头那一句、推进行行尾的字（mac「只搜主目录」/「主目录和另加的 N 个文件夹」；Windows 平常搜的是整个索引，所以只说另加了几个）。</summary>
    private static string FileScopeStatus(int count) => count == 0 ? T("没有另加的文件夹") : T("另加了 {0} 个文件夹", count);

    private void BuildFileScope()
    {
        var folders = FileSearch.Folders();
        var drives = FileSearch.ConnectedDrives();
        AddSubpageHeader("launcher", FileScopeSub, FileScopeStatus(folders.Count));
        var listName = T("另外搜这些文件夹");
        _content.Children.Add(Anchor("launcher.fileFolders", (FrameworkElement)SettingsUi.Section(listName, null,
            T("「open」「find」和空格开头的文件搜索也搜这些文件夹和它们的子文件夹：外接盘、网络盘、没进 Windows 搜索索引的文件夹。node_modules、build 这类目录照旧不搜。盘没连接时跳过。不在索引里的要现扫（几秒封顶），文件特别多时可能列不全。名单只留在这台电脑，不跟着导出和同步。"))));

        // 从设置现读再改、整张换掉（文件搜索在线程池里读它）
        void Store(IEnumerable<string> updated)
        {
            var list = updated.ToList();
            SettingsService.Current.LauncherFileFolders = list.Count == 0 ? null : list;
            SettingsService.Save();
            SearchIndexStatus.Forget();
            BuildPage("launcher");
        }

        var rows = new List<Border>();
        foreach (var path in folders)
        {
            var row = FileScopeRow(path, FileScope.IsConnected(path, drives));
            // 「−」和 Delete 走这一项（ListEditBar / ListKey 认「删除」）
            SettingsUi.RememberAction(row, T("删除"), true,
                () => Store(FileSearch.Folders().Where(item => !string.Equals(item, path, StringComparison.OrdinalIgnoreCase))));
            rows.Add(row);
        }

        // 空着时框里一行次要字（mac 列表里的那一行）
        _content.Children.Add(rows.Count == 0
            ? (UIElement)SettingsUi.Row(new TextBlock { Text = T("没有另加的文件夹"), Foreground = Theme.SecondaryText() })
            : ReorderableList(rows, listName, null));

        var add = new Button();
        AutomationProperties.SetName(add, T("添加文件夹"));
        ToolTipService.SetToolTip(add, T("添加文件夹"));
        add.Click += async (_, _) =>
        {
            // 从「此电脑」开始（mac 从 /Volumes）：要加的多半是外接盘、网络盘
            var picker = new FolderPicker(AppWindow.Id)
            {
                SuggestedStartLocation = PickerLocationId.ComputerFolder,
                CommitButtonText = T("添加"),
            };
            var picked = await picker.PickMultipleFoldersAsync();
            if (picked is not { Count: > 0 })
            {
                return;
            }

            var current = FileSearch.Folders();
            var added = picked.Select(folder => FileScope.Normalize(folder.Path))
                .Where(path => path.Length > 0 && !current.Contains(path, StringComparer.OrdinalIgnoreCase))
                .ToList();
            if (added.Count > 0)
            {
                Store(current.Concat(added));
            }
        };
        _content.Children.Add(ListEditBar(listName, add, T("移除所选的文件夹")));
        if (folders.Count == 0)
        {
            return;
        }

        // 插上、拔掉盘：盘符表变了就重画这一页（ponytail: 两秒看一眼，要当场变就在隐藏窗口里收 WM_DEVICECHANGE）
        var watch = DispatcherQueue.CreateTimer();
        watch.Interval = TimeSpan.FromSeconds(2);
        watch.Tick += (timer, _) =>
        {
            if (IsClosed)
            {
                timer.Stop();
                return;
            }

            if (!FileSearch.ConnectedDrives().SequenceEqual(drives))
            {
                BuildPage("launcher");
            }
        };
        watch.Start();
        _pageStops.Add(watch.Stop);
    }

    /// <summary>
    /// 一行（mac ScopeRow）：盘 / 文件夹的符号（次要色、格子宽 16）、名字、路径（次要色、中间截断），没接上时路径后面「（未连接）」；悬停全路径。
    /// 不碰盘：是不是外接 / 网络盘只问盘符的种类。行里垫一块藏着的选中底，同程序名单（AppListRow）。
    /// </summary>
    private static Border FileScopeRow(string path, bool connected)
    {
        var line = new Grid { ColumnSpacing = 8 };
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        line.Children.Add(new FontIcon
        {
            Glyph = !connected || FileScope.IsDrive(path) || IsRemovable(path) ? Glyphs.Drive : Glyphs.Folder,
            FontSize = 14,
            Foreground = Theme.SecondaryText(),
            HorizontalAlignment = HorizontalAlignment.Center,
            VerticalAlignment = VerticalAlignment.Center,
        });
        var name = new TextBlock
        {
            Text = FileScope.Name(path),
            MaxWidth = 220,
            MaxLines = 1,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(name, 1);
        line.Children.Add(name);
        var shown = LauncherText.MiddleEllipsis(path, 56);
        var place = new TextBlock
        {
            Text = connected ? shown : T("{0}（未连接）", shown),
            Foreground = Theme.SecondaryText(),
            MaxLines = 1,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(place, 2);
        line.Children.Add(place);

        var row = SettingsUi.Row(line);
        if (row.Child is Grid grid)
        {
            grid.Children.Insert(0, new Border
            {
                Name = PickedMarkName,
                Margin = new Thickness(-8, -6, -8, -6),
                CornerRadius = new CornerRadius(5),
                Background = Theme.Brush("Kitty.Accent", Theme.AccentColor),
                Opacity = 0.2,
                IsHitTestVisible = false,
                Visibility = Visibility.Collapsed,
            });
        }

        ToolTipService.SetToolTip(row, path);
        AutomationProperties.SetName(row, connected ? path : T("{0}（未连接）", path));
        return row;
    }

    /// <summary>U 盘、网络盘、光驱：GetDriveType 只看盘符的种类，不碰盘。USB 硬盘多半报成固定盘，那就是文件夹的符号。</summary>
    private static bool IsRemovable(string path)
        => path.StartsWith(@"\\", StringComparison.Ordinal) ||
           (path.Length > 1 && path[1] == ':' && new DriveInfo(path[..1]).DriveType != DriveType.Fixed);
}
