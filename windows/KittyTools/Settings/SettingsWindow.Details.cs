// 编辑网页搜索、状态、提醒的详情页（PLAN-v23 E1，照 mac SearchEngineDetail / StatusPresetDetail / ReminderDetail）：点一行推进一页详情，
// 改了就存（停手 300 ms 写一次，离开这一页前先写掉），有问题页头写橙字、不拦着；标题 / 名称空着时存的留原来的。
// 「‹ 上一页」、Alt + ← / 鼠标侧键回列表（GoBack），底下有删除。
// 下面是 mac 的分组表单（Form{Section}.grouped，PLAN-v44 复查共用 2）：一节一个圆角框（GroupCards 连）、行间细线，行 = 左边名字右边控件，
// 组名在框上、页脚在框下，删除单独一节、也在框里。
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI.Dispatching;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    /// <summary>开着的详情页：哪一页（launcher-web / statusScreen / reminders）、哪一条。</summary>
    private (string Page, string Id)? _detail;

    private DispatcherQueueTimer? _detailTimer;

    /// <summary>页头那一行状态（自检读）。</summary>
    private TextBlock? _detailStatusForProbe;
    private Action? _detailSave;

    /// <summary>推进一条的详情页。</summary>
    private void OpenDetail(string page, string id)
    {
        _detail = (page, id);
        BuildDetailPage(page);
    }

    /// <summary>
    /// 建详情所在的那一页：网页搜索的详情在 启动器 › 网页搜索与快捷链接 这个子页里（mac WebSearchPage 推进 SearchEngineDetail），
    /// 没有叫 launcher-web 的页——直接 BuildPage("launcher-web") 会落到默认的通用页（复查 B1）。
    /// </summary>
    private void BuildDetailPage(string page)
    {
        if (page == "launcher-web")
        {
            _launcherSubpage = "web";
            BuildPage("launcher");
            return;
        }

        BuildPage(page);
    }

    /// <summary>回列表（「‹」、Alt + ←、删除之后）。</summary>
    private void CloseDetail()
    {
        if (_detail is not { } detail)
        {
            return;
        }

        FlushDetail();
        _detail = null;
        BuildDetailPage(detail.Page);
    }

    /// <summary>改了：停手 300 ms 再存（打字时不每个字写一次设置）。</summary>
    private void SaveDetailSoon(Action save)
    {
        _detailSave = save;
        if (_detailTimer is null)
        {
            _detailTimer = DispatcherQueue.CreateTimer();
            _detailTimer.Interval = TimeSpan.FromMilliseconds(300);
            _detailTimer.IsRepeating = false;
            _detailTimer.Tick += (_, _) => FlushDetail();
        }

        _detailTimer.Stop();
        _detailTimer.Start();
    }

    /// <summary>还没写的改动现在写掉（离开详情页、换页、关窗前）。</summary>
    private void FlushDetail()
    {
        _detailTimer?.Stop();
        var save = _detailSave;
        _detailSave = null;
        save?.Invoke();
    }

    /// <summary>
    /// 详情页的页头（mac DetailHeader，PLAN-v53）：工具栏的 ‹ 回上一页和这一项的名字（跟着改），页头是这一项自己的图（表情、网站图标、插件的色块）+ 一句状态
    /// （有问题时橙字），钉在表单上面。trailing：行尾的东西（还没存的提醒那颗「添加」）。
    /// Rename：名字改了调它——工具栏、窗口标题、读屏念的一起换（名字空着时照旧写原来的，由调用方给）。
    /// </summary>
    private (Action<string> Rename, TextBlock Status) AddDetailHeader(string backTitle, string title, FrameworkElement? icon = null, FrameworkElement? trailing = null)
    {
        SetBack(backTitle, T("返回{0}", backTitle), () => GoBack());
        var line = SettingsUi.PageLine(title, string.Empty, icon: icon, trailing: trailing, maxLines: 2);
        AutomationProperties.SetLiveSetting(line.Text, Microsoft.UI.Xaml.Automation.Peers.AutomationLiveSetting.Polite);
        AddHeader(line.View);
        _titleOverride = title;
        _detailStatusForProbe = line.Text;
        return (name =>
        {
            line.Rename(name);
            _titleOverride = name;
            UpdateTitle();
        }, line.Text);
    }

    /// <summary>
    /// 详情页最下面的删除（危险色）：自己一节、在框里（mac 单独一个 Section 里的 DangerButton）；没改过的自带项直接删，别的先问。
    /// enabled = false 时灰着、框下面写 footnote（状态只剩一个时「至少留一个状态。」）。
    /// </summary>
    private void AddDetailDelete(string title, bool ask, string question, string message, Action remove, bool enabled = true, string? footnote = null)
    {
        var button = new Button
        {
            Content = ask ? title + "…" : title,
            Foreground = Theme.Critical(),
            IsEnabled = enabled,
        };
        button.Click += async (_, _) =>
        {
            if (ask && !await ConfirmDeleteAsync(question, message))
            {
                return;
            }

            _detailSave = null;
            _detailTimer?.Stop();
            remove();
            _detail = null;
        };
        AddDetailGap();
        _content.Children.Add(SettingsUi.Row(button));
        if (footnote is not null)
        {
            _content.Children.Add(SettingsUi.Footnote(footnote));
        }
    }

    private async Task<bool> ConfirmDeleteAsync(string question, string message)
    {
        var dialog = new ContentDialog
        {
            RequestedTheme = Theme.ElementTheme,
            Title = question,
            Content = message,
            PrimaryButtonText = T("删除"),
            CloseButtonText = T("取消"),
            DefaultButton = ContentDialogButton.Close,
            XamlRoot = _content.XamlRoot,
        };
        return await dialog.ShowAsync() == ContentDialogResult.Primary;
    }

    /// <summary>
    /// 「图标」那一行（REVIEW G9，mac SymbolGrid + EmojiPreview）：名字在左上（同别的行），格子靠右，中间那一大块里居中放选中表情的大预览
    /// （120 见方，一直播动画，减弱动态效果时静止）和它的名字；没选图标时中间空着（mac 同样不画色块）。
    /// 返回这一行（在详情页第一节里，同标题、说明一个框）和换预览的方法（选了别的图标时调）。
    /// </summary>
    private static (Border Row, Action<string> Show) IconPicker(Panel grid)
    {
        var preview = new ContentControl { Width = 120, Height = 120, IsTabStop = false };
        // 预览下面那行字（R107，mac EmojiPreview）：自带的、动画表情写名字，系统表情写「系统表情」，没选图标时空着
        var caption = new TextBlock
        {
            FontSize = Theme.Size.Caption,
            Foreground = Theme.SecondaryText(),
            HorizontalAlignment = HorizontalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
            MaxLines = 1,
            MaxWidth = 120,
        };
        var column = new StackPanel
        {
            Spacing = 6,
            VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center,
            Children = { preview, caption },
        };
        AutomationProperties.SetAccessibilityView(column, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        AutomationProperties.SetName(grid, T("图标"));
        grid.VerticalAlignment = VerticalAlignment.Top;
        var label = new TextBlock { Text = T("图标"), VerticalAlignment = VerticalAlignment.Top };
        var line = new Grid { ColumnSpacing = 12 };
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        line.Children.Add(label);
        Grid.SetColumn(column, 1);
        line.Children.Add(column);
        Grid.SetColumn(grid, 2);
        line.Children.Add(grid);
        return (SettingsUi.Row(line), id =>
        {
            preview.Content = id.Length > 0 ? StatusEmoji.Create(id, 120, animated: !Motion.Reduced) : null;
            caption.Text = id.Length == 0 ? string.Empty
                : StatusEmojiCatalog.IsPackSymbol(id) ? EmojiPack.Catalog?.Caption(id) ?? T("动画表情")
                : StatusEmojiCatalog.Name(id) ?? (StatusEmojiCatalog.IsCustom(id) ? T("系统表情") : string.Empty);
        });
    }

    /// <summary>
    /// 「自动下载动画表情」的说明（R107，mac EmojiPackToggle.footnote）：照 mac 设置改版 S5 放在那一行的 ⓘ 里（R166，原来写在节的说明里）。
    /// 一个多大照 release emoji-pack-1-win 实际的平均。
    /// </summary>
    private static string EmojiPackFootnote =>
        T("在「动画表情」里挑的，第一次用到时从 Kitty Tools 在 GitHub 上的发布页下载那个动画（一个约 0.5 MB，不带任何个人信息），存在这台电脑上、最多 50 MB；没下好、没联网时先显示系统表情，已经下好的照样动。");

    /// <summary>「自动下载动画表情」那一行（R107，mac EmojiPackToggle；状态屏页「动画」、提醒页「图标」两处是同一个设置）。</summary>
    private void AddEmojiPackToggle()
    {
        var settings = SettingsService.Current;
        // 登记在状态屏那一处（同 mac SettingsIndex statusEmojiDownloads）：搜到了落到状态屏页的这一行
        Anchor("statusScreen.emojiDownloads", AddToggle(T("自动下载动画表情"), T("关掉后没下好的先显示系统表情"),
            settings.EmojiPackDownloads,
            isOn =>
            {
                settings.EmojiPackDownloads = isOn;
                SettingsService.Save();
            }, EmojiPackFootnote));
    }

    /// <summary>
    /// 详情页里的一节（mac Form 的一个 Section）：组名（没有就和上一节之间空一截）+ 这几样。行（Card、Row、DetailRow）由 GroupCards 连成一个框，
    /// 别的（页脚 Footnote）在框下面。
    /// </summary>
    private void AddDetailSection(string? title, params UIElement[] elements)
    {
        if (title is not null)
        {
            _content.Children.Add(SettingsUi.Section(title));
        }
        else
        {
            AddDetailGap();
        }

        foreach (var element in elements)
        {
            _content.Children.Add(element);
        }
    }

    /// <summary>没有组名的一节和上一节之间空一截（GroupCards 碰到不是行的东西就断开框；第一节前面不空）。</summary>
    private void AddDetailGap()
    {
        if (_content.Children.Count > 0)
        {
            _content.Children.Add(new Border { Height = 8 });
        }
    }

    /// <summary>
    /// 详情页的一行（mac SettingRow 包着 Picker / Toggle / TextField）：左边名字（+ 一句副标题），右边控件；输入框宽 260（mac maxWidth）。
    /// 控件的读屏名没设过时用这一行的名字（原来靠 Header 念）。info：行尾的 ⓘ（mac SettingRow）。
    /// </summary>
    private static Border DetailRow(string title, FrameworkElement control, string subtitle = "", string? info = null)
    {
        if (string.IsNullOrEmpty(AutomationProperties.GetName(control)))
        {
            AutomationProperties.SetName(control, title);
        }

        control.VerticalAlignment = VerticalAlignment.Center;
        if (control is ToggleSwitch toggle)
        {
            // 同 SettingsUi.Toggle：右边不留「开 / 关」字
            toggle.OnContent = string.Empty;
            toggle.OffContent = string.Empty;
            toggle.MinWidth = 0;
        }

        if (control is TextBox)
        {
            control.Width = 260;
        }

        control.HorizontalAlignment = HorizontalAlignment.Right;
        return SettingsUi.Card(title, subtitle, control, info: info);
    }

    /// <summary>
    /// 详情页里一行分段（radios：横排单选）：名字 + 一句在左、控件在右（mac Picker .segmented / .radioGroup 的那一行）。View 是这一行。
    /// before：排在控件左边的东西（试听）；info：行尾的 ⓘ。
    /// </summary>
    private static SettingsUi.ChoiceView DetailChoice(string title, string subtitle, string[] items, int selected, bool radios = false, UIElement? before = null, string? info = null)
    {
        SettingsUi.ChoiceView? choice = null;
        var control = radios
            ? SettingsUi.Radios(items, selected, index => choice?.Raise(index), title)
            : SettingsUi.Segmented(items, selected, index => choice?.Raise(index), title);
        choice = new SettingsUi.ChoiceView { View = DetailRow(title, before is null ? control : SettingsUi.Beside(before, control), subtitle, info), SelectedIndex = Math.Clamp(selected, 0, Math.Max(0, items.Length - 1)) };
        return choice;
    }

    /// <summary>详情页里整行铺开的几张大卡（Thumbnails.LargeRow，mac .largeCards）：用法同 DetailChoice。画的内容变了（换了图标）调 redraw。</summary>
    private static SettingsUi.ChoiceView DetailCards(string title, Func<int, string> caption, string[] names, Func<int, double, FrameworkElement> draw, int selected, out Action redraw)
    {
        SettingsUi.ChoiceView? choice = null;
        var at = Math.Clamp(selected, 0, Math.Max(0, names.Length - 1));
        choice = new SettingsUi.ChoiceView { View = Thumbnails.LargeRow(title, caption, null, names, draw, at, index => choice?.Raise(index), out redraw), SelectedIndex = at };
        return choice;
    }

    /// <summary>详情页里一行右边的小缩略图（Thumbnails.Row）：用法同 DetailChoice。</summary>
    private static SettingsUi.ChoiceView DetailThumbnails(string title, Func<int, string> caption, string[] names, Func<int, FrameworkElement> draw, int selected)
    {
        SettingsUi.ChoiceView? choice = null;
        var at = Math.Clamp(selected, 0, Math.Max(0, names.Length - 1));
        choice = new SettingsUi.ChoiceView { View = Thumbnails.Row(title, caption, null, names, draw, at, index => choice?.Raise(index)), SelectedIndex = at };
        return choice;
    }

    /// <summary>一行（Card）换个名字（随选项换名字的那行：提醒的「日期和时间 / 时间 / 从」）。</summary>
    private static void SetRowTitle(Border row, string title)
    {
        if (RowHeading(row) is { } heading)
        {
            heading.Text = title;
        }

        AutomationProperties.SetName(row, title);
    }

    /// <summary>Card 那一行的名字（文字那一栏的第一行；行首没有身份图标时文字栏是行里第一个 StackPanel）。</summary>
    private static TextBlock? RowHeading(Border row)
        => row.Child is Grid grid && grid.Children.OfType<StackPanel>().FirstOrDefault() is { } text ? text.Children.FirstOrDefault() as TextBlock : null;

    /// <summary>
    /// 详情页里跟着选项露出 / 收起的行（mac Form 里的 if）：显隐真变了才动，变了就把这一页的框重连一遍（GroupCards 只盯建页时露着的行），
    /// animate 时新露出来的那几行淡入（Reveal）。
    /// </summary>
    private void ShowRows(bool animate, params (UIElement Row, bool Shown)[] rows)
    {
        var appeared = new List<UIElement>();
        var changed = false;
        foreach (var (row, shown) in rows)
        {
            var visibility = shown ? Visibility.Visible : Visibility.Collapsed;
            if (row.Visibility == visibility)
            {
                continue;
            }

            row.Visibility = visibility;
            changed = true;
            if (shown)
            {
                appeared.Add(row);
            }
        }

        if (!changed)
        {
            return;
        }

        SettingsUi.GroupCards(_content, _content.Spacing);
        if (animate && appeared.Count > 0)
        {
            Reveal(appeared.ToArray());
        }
    }
}
