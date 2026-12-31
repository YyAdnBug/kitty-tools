// 资源管理器右键的几个框（PLAN-v33）：选文件夹（系统的，挂在 HiddenWindow 上，同截图「另存为」）、「其他格式和选项…」（照 mac CompressOptions：
// 格式、级别、分别压缩、压完把原件移到回收站；上次选的格式、级别、分别压缩记着，移到回收站不记）、解压的密码。
// 后两个用「小窗口 + ContentDialog」（同 Recovery.PromptAsync）：右键交过来时设置窗多半没开。
// ponytail: 框挂在隐藏窗口 / 新开的小窗口上，从资源管理器点过来能不能到最前看系统让不让（转请求的那个进程调了 AllowSetForegroundWindow）；不到最前再改。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.Windows.Storage.Pickers;

namespace KittyTools;

internal static class ExplorerDialogs
{
    /// <summary>选一个文件夹；取消、出错给 null。</summary>
    public static async Task<string?> PickFolderAsync()
    {
        try
        {
            var picker = new FolderPicker(Microsoft.UI.Win32Interop.GetWindowIdFromWindow(HiddenWindow.Hwnd));
            var folder = await picker.PickSingleFolderAsync();
            return folder is null || string.IsNullOrEmpty(folder.Path) ? null : folder.Path;
        }
        catch (Exception ex)
        {
            Log.Warn($"explorer.pick-folder-failed {ex.GetType().Name}");
            return null;
        }
    }

    /// <summary>「其他格式和选项…」：取消给 null。</summary>
    public static async Task<ExplorerArchives.Choice?> AskCompressAsync(List<string> items)
    {
        var settings = SettingsService.Current;
        var formats = TarArchives.Writable(ExplorerMenuHost.Caps);
        var last = TarArchives.FromKey(settings.FinderCompressFormat) is { } stored && formats.Contains(stored) ? stored : ArchiveFormat.Zip;
        var levels = Enum.GetValues<ArchiveLevel>();
        var format = new ComboBox { Header = T("格式"), MinWidth = 220 };
        foreach (var candidate in formats)
        {
            format.Items.Add(TarArchives.Title(candidate));
        }

        format.SelectedIndex = formats.ToList().IndexOf(last);
        var hint = new TextBlock { TextWrapping = TextWrapping.Wrap, Foreground = Theme.SecondaryText(), MaxWidth = 360 };
        var level = new ComboBox { Header = T("压缩级别"), MinWidth = 220 };
        foreach (var candidate in levels)
        {
            level.Items.Add(new ComboBoxItem { Content = TarArchives.LevelTitle(candidate) });
        }

        level.SelectedIndex = Array.IndexOf(levels, TarArchives.LevelFromKey(settings.FinderCompressLevel));
        var separately = new CheckBox { Content = T("分别压缩每一项（{0} 个包）", items.Count), IsChecked = settings.FinderCompressSeparately };
        // 移到回收站是危险操作：字用危险色（同 mac）
        var trash = new CheckBox
        {
            Content = new TextBlock { Text = T("压缩完把原件移到回收站（先检查压缩包能完整解开）"), TextWrapping = TextWrapping.Wrap, Foreground = new SolidColorBrush(Theme.Shot.Danger) },
        };

        void Refresh()
        {
            var chosen = formats[Math.Max(0, format.SelectedIndex)];
            hint.Text = TarArchives.Hint(chosen);
            var allowed = TarArchives.Levels(chosen);
            level.IsEnabled = allowed.Count > 0;
            for (var index = 0; index < levels.Length; index++)
            {
                ((ComboBoxItem)level.Items[index]).IsEnabled = allowed.Contains(levels[index]);
            }

            if (allowed.Count > 0 && !allowed.Contains(levels[Math.Max(0, level.SelectedIndex)]))
            {
                level.SelectedIndex = Array.IndexOf(levels, ArchiveLevel.Normal);
            }
        }

        format.SelectionChanged += (_, _) => Refresh();
        Refresh();
        var panel = new StackPanel { Spacing = 10 };
        panel.Children.Add(new TextBlock { Text = T("压缩包放在旁边，重名时名字加「 (2)」。"), TextWrapping = TextWrapping.Wrap });
        panel.Children.Add(format);
        panel.Children.Add(hint);
        panel.Children.Add(level);
        if (items.Count > 1)
        {
            panel.Children.Add(separately);
        }

        panel.Children.Add(trash);
        var title = items.Count == 1 ? T("压缩「{0}」", Path.GetFileName(items[0])) : T("压缩 {0} 项", items.Count);
        if (!await ShowAsync(title, panel, T("压缩")))
        {
            return null;
        }

        var choice = new ExplorerArchives.Choice(
            formats[Math.Max(0, format.SelectedIndex)],
            levels[Math.Max(0, level.SelectedIndex)],
            items.Count > 1 && separately.IsChecked == true,
            trash.IsChecked == true);
        settings.FinderCompressFormat = TarArchives.Key(choice.Format);
        settings.FinderCompressLevel = TarArchives.LevelKey(choice.Level);
        if (items.Count > 1)
        {
            settings.FinderCompressSeparately = choice.Separately;
        }

        SettingsService.Save();
        return choice;
    }

    /// <summary>解压的密码；取消、空着给 null。</summary>
    public static async Task<string?> AskPasswordAsync(string name, bool wrong)
    {
        var box = new PasswordBox { PlaceholderText = T("密码"), MinWidth = 260 };
        var panel = new StackPanel { Spacing = 10 };
        panel.Children.Add(new TextBlock { Text = T("输入解压的密码。") });
        panel.Children.Add(box);
        var ok = await ShowAsync(wrong ? T("密码不对，再输一次") : T("「{0}」有密码", name), panel, T("解压"));
        return ok && box.Password.Length > 0 ? box.Password : null;
    }

    /// <summary>写了 confirm 的右键脚本（mac runFromFinder 的「运行「X」？」）：detail 是它写的那句，没写哪一句的说选中了几项；空的不出正文。</summary>
    public static Task<bool> AskRunAsync(string title, string detail)
        => ShowAsync(T("运行「{0}」？", title), new TextBlock { Text = detail, TextWrapping = TextWrapping.Wrap, MaxWidth = 360 }, T("运行"));

    /// <summary>小窗口 + ContentDialog（XamlRoot 要等内容 Loaded 以后才有）；按了主按钮给 true。</summary>
    private static async Task<bool> ShowAsync(string title, UIElement content, string primary)
    {
        var window = new Window { Title = Paths.ProductName };
        try
        {
            var root = new Grid();
            var loaded = new TaskCompletionSource();
            root.Loaded += (_, _) => loaded.TrySetResult();
            window.Content = root;
            window.Activate();
            await loaded.Task;
            var dialog = new ContentDialog
            {
                RequestedTheme = Theme.ElementTheme,
                Title = title,
                Content = content,
                PrimaryButtonText = primary,
                CloseButtonText = T("取消"),
                DefaultButton = ContentDialogButton.Primary,
                XamlRoot = root.XamlRoot,
            };
            return await dialog.ShowAsync() == ContentDialogResult.Primary;
        }
        catch (Exception ex)
        {
            Log.Error("explorer.dialog-failed", ex);
            return false;
        }
        finally
        {
            try
            {
                window.Close();
            }
            catch
            {
                // 关不掉就算了。
            }
        }
    }
}
