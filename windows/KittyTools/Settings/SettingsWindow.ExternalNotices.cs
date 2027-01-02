// 设置 › 通用 › 其他 App 发来的提示（PLAN-v45 R241，照 mac Settings/ExternalNoticesPage.swift）：从「提示」一组最下面推进来。
// 开关（默认关，开着才登记 kittytools:// 网址）、提示音（选单同提醒：不响 / 系统的 / 自己选过的文件 / 选择文件…，选了就试听）、
// 来源（问过的程序和命令行，各一个开关，问过能不能带按钮的下面再一个，右键移除；关掉的不再显示，移除的下次发来时再问）、怎么发（例子能拷贝、字段说明）。
// 开关、名单、提示音是这台电脑自己的（不导出、不同步，同 mac 不注册默认值）。行为在 Shell/PublicLinks.cs。
// 「怎么发」下面默认收起的「更多例子」（PLAN-v58）：PowerShell、命令提示符、带进度的任务、等你点一下、Claude Code（批准命令、提醒）、Codex、别的程序各一段，文字在 Core NotifyExamples。
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.Windows.Storage.Pickers;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    /// <summary>「提示」一组最下面那一行的行尾（同 mac ExternalNoticesPage.summary）：关 / 开 / 允许了 N 个。</summary>
    private static string ExternalSummary()
    {
        var settings = SettingsService.Current;
        if (!settings.ExternalNotices)
        {
            return T("关");
        }

        var allowed = settings.ExternalSources?.Count(source => source.Allowed) ?? 0;
        return allowed == 0 ? T("开") : T("允许了 {0} 个", allowed);
    }

    /// <summary>一直露着的那条例子（命令提示符里能直接跑）。</summary>
    private static string ExternalExample
        => $"start \"\" \"{PublicLinks.Scheme}://notify?title=Build%20done&level=success&sound=1\"";

    private void BuildExternalNotices()
    {
        var settings = SettingsService.Current;
        AddSubpageHeader("general", "external", () => new SettingsSummary.RowValue(ExternalSummary()));
        Anchor("general.externalNotices", AddToggle(T("接收其他 App 发来的提示"), T("脚本、AI 工具跑完、出错、等你确认时，能把提示推到屏幕上"),
            settings.ExternalNotices, isOn =>
            {
                settings.ExternalNotices = isOn;
                SettingsService.Save();
                BuildPage("general");
            }, T("每个程序第一次发来时先问你；浏览器打开的不接收；开着全屏程序、演示时只记下、不弹出。只在开着时登记 kittytools:// 网址，关掉就删掉。")));
        Anchor("general.externalSound", AddExternalSound());

        _content.Children.Add(SettingsUi.Section(L10n.Id("external.sources", "来源")));
        var sources = settings.ExternalSources ?? new List<ExternalSource>();
        if (sources.Count == 0)
        {
            _content.Children.Add(SettingsUi.Row(new TextBlock { Text = T("还没有程序发来过提示"), Foreground = Theme.SecondaryText() }));
        }

        var now = DateTimeOffset.Now;
        foreach (var source in sources)
        {
            var key = source.Key;
            var title = source.Name ?? T("命令行");
            var seen = T("上次：{0}", SettingsSummary.Ago(DateTimeOffset.FromUnixTimeMilliseconds(source.LastSeen).ToLocalTime(), now));
            // 按 exe 路径认的：「上次」下面把位置也列出来（mac isUnsigned 时列位置）
            var detail = source.Path is { } path ? seen + "\n" + path : seen;
            var allow = SettingsUi.Toggle(source.Allowed, isOn =>
            {
                PublicLinks.SetAllowed(key, isOn);
                // 页头「允许了 N 个」跟上
                BuildPage("general");
            }, title);
            // 移除在右键菜单里（同 mac，页脚写着；原来行尾一颗按钮）
            var remove = new MenuFlyoutItem { Text = T("移除") };
            remove.Click += (_, _) =>
            {
                PublicLinks.Forget(key);
                BuildPage("general");
            };
            // 前面是程序的图标（mac 来源的图标，20），命令行是命令提示符
            FrameworkElement leading;
            if (source.Path is { } exe)
            {
                var icon = new Border
                {
                    Width = 20,
                    Height = 20,
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = new FontIcon { Glyph = Glyphs.AppPlaceholder, FontSize = 16, Foreground = Theme.SecondaryText() },
                };
                _ = LoadAppIconAsync(icon, exe);
                leading = icon;
            }
            else
            {
                leading = KindTile.Create("general", Glyphs.TerminalFilled, 20);
            }

            var card = SettingsUi.Card(title, detail, allow, leading: leading);
            card.ContextFlyout = new MenuFlyout { Items = { remove } };
            _content.Children.Add(card);
            AddExternalAsks(source);
        }

        if (sources.Count > 0)
        {
            _content.Children.Add(SettingsUi.Footnote(T("关掉的不再显示；右键移除，下次发来时再问。")));
        }

        _content.Children.Add(Anchor("general.externalFormat", (FrameworkElement)SettingsUi.Section(T("怎么发"))));
        // 第一条：网址下面写有哪些字段，行尾「拷贝」（同 mac，都在这一行里）
        var format = new StackPanel { Spacing = 2, VerticalAlignment = VerticalAlignment.Center };
        format.Children.Add(new TextBlock
        {
            Text = ExternalExample,
            FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Cascadia Mono, Consolas"),
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            IsTextSelectionEnabled = true,
        });
        format.Children.Add(new TextBlock
        {
            Text = T("title 必填；可选 body、level（info / success / warning / error）、duration（2–30 秒）、sound（1 响上面选的声音，也可以写一个声音的名字）、openUrl（点一下打开的网页，或已安装 App 自己的链接）"),
            FontSize = 12,
            Foreground = Theme.SecondaryText(),
            TextWrapping = TextWrapping.Wrap,
        });
        _content.Children.Add(SettingsUi.Row(WithCopy(format, ExternalExample)));
        AddMoreExamples();
    }

    /// <summary>「更多例子」（mac 57896472，默认收起）：整行能点，行尾 › 展开时转 90°；下面一段一行：标题、说明、「拷贝」，再下面是代码。</summary>
    private void AddMoreExamples()
    {
        var chevron = new FontIcon { Glyph = Glyphs.ChevronRight, FontSize = 14, Foreground = Theme.SecondaryText() };
        var label = new Grid { ColumnSpacing = 12 };
        label.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        label.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        label.Children.Add(new TextBlock { Text = T("更多例子") });
        Grid.SetColumn(chevron, 1);
        label.Children.Add(chevron);
        // 按钮伸到行的内边距外面（Row 是 12 × 10）：整行都能点
        var head = new Button
        {
            Content = label,
            HorizontalAlignment = HorizontalAlignment.Stretch,
            HorizontalContentAlignment = HorizontalAlignment.Stretch,
            Margin = new Thickness(-12, -10, -12, -10),
            Padding = new Thickness(12, 10, 12, 10),
            BorderThickness = new Thickness(0),
            CornerRadius = new CornerRadius(0),
        };
        SettingsUi.Plain(head);
        SettingsUi.PressRow(head, label);
        AutomationProperties.SetName(head, T("更多例子"));
        _content.Children.Add(SettingsUi.Row(head));

        var rows = NotifyExamples.All(PublicLinks.Scheme).Select(ExampleRow).ToArray();
        foreach (var row in rows)
        {
            row.Visibility = Visibility.Collapsed;
            _content.Children.Add(row);
        }

        head.Click += (_, _) =>
        {
            var open = !Motion.IsUnfolded(rows[0]);
            Motion.RotateTo(chevron, open ? 90 : 0, MotionCurve.Settle);
            AutomationProperties.SetItemStatus(head, open ? T("已展开") : string.Empty);
            ShowRows(animate: true, rows.Select(row => ((FrameworkElement)row, open)).ToArray());
        };
    }

    private static Border ExampleRow(NotifyExample example)
    {
        var text = new StackPanel { Spacing = 2 };
        text.Children.Add(new TextBlock { Text = example.Title, TextWrapping = TextWrapping.Wrap });
        text.Children.Add(new TextBlock { Text = example.Note, TextWrapping = TextWrapping.Wrap, Foreground = Theme.SecondaryText() });
        var code = GuideCode(example.Code);
        code.Padding = new Thickness(8);
        return SettingsUi.Row(new StackPanel { Spacing = 6, Margin = new Thickness(0, 4, 0, 4), Children = { WithCopy(text, example.Code, example.Title), code } });
    }

    /// <summary>左边是字、行尾「拷贝」：也记进剪贴板历史（mac Paster.write(record:)）。of：哪一段，几颗「拷贝」读屏分得开。</summary>
    private static Grid WithCopy(StackPanel text, string code, string? of = null)
    {
        var copy = SettingsUi.CopyButton(() =>
        {
            if (!ClipboardWriter.WriteText(code))
            {
                return false;
            }

            ClipboardService.Instance?.MarkOwnWrite();
            ClipboardService.Instance?.Store.RecordOwnText(code);
            return true;
        });
        if (of is not null)
        {
            AutomationProperties.SetHelpText(copy, of);
        }

        var row = new Grid { ColumnSpacing = 12 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.Children.Add(text);
        Grid.SetColumn(copy, 1);
        row.Children.Add(copy);
        return row;
    }

    /// <summary>
    /// 「提示音」：不响 / 系统的 / 自己选过的文件 / 选择文件…（同提醒详情页的那个选单，PLAN-v16 E2）；选了就试听。没存过 = 玻璃。
    /// </summary>
    private Border AddExternalSound()
    {
        var settings = SettingsService.Current;
        var ids = new List<string> { string.Empty };
        ids.AddRange(Reminders.WindowsChimes.Select(item => item.Name));
        ids.AddRange(ReminderSound.Files().Where(id => !ids.Contains(id)));
        var current = settings.ExternalSound ?? Reminders.DefaultChime;
        if (!ids.Contains(current))
        {
            ids.Add(current);
        }

        List<string> Titles() => ids.Select(id => id.Length == 0 ? T("不响") : Reminders.ChimeTitle(id, ReminderSound.Exists(id))).Append(T("选择文件…")).ToList();
        var combo = new ComboBox { ItemsSource = Titles(), SelectedIndex = ids.IndexOf(current), MinWidth = 160 };
        AutomationProperties.SetName(combo, T("提示音"));
        var index = combo.SelectedIndex;
        combo.SelectionChanged += async (_, _) =>
        {
            if (combo.SelectedIndex < 0 || combo.SelectedIndex == index)
            {
                return;
            }

            if (combo.SelectedIndex < ids.Count)
            {
                index = combo.SelectedIndex;
                settings.ExternalSound = ids[index];
                SettingsService.Save();
                if (ids[index].Length > 0)
                {
                    ReminderSound.Play(ids[index], preview: true, limitSeconds: PublicLinkRules.SoundSeconds);
                }

                return;
            }

            // 「选择文件…」：先回到原来那个（取消了就是它），选好了再换
            combo.SelectedIndex = index;
            string id;
            try
            {
                var picker = new FileOpenPicker(AppWindow.Id);
                foreach (var extension in Reminders.ChimeFileExtensions)
                {
                    picker.FileTypeFilter.Add("." + extension);
                }

                var file = await picker.PickSingleFileAsync();
                if (file is null || string.IsNullOrEmpty(file.Path))
                {
                    return;
                }

                id = await ReminderSound.ImportAsync(file.Path);
            }
            catch (InvalidOperationException ex)
            {
                // 太大、放不出来（ReminderSound.ImportAsync 的说法）
                NoticeHost.Show(T("没能用这个文件"), ex.Message, NoticeTone.Warning);
                return;
            }
            catch (Exception ex)
            {
                Log.Error("links.sound-pick-failed", ex);
                NoticeHost.Show(T("没能打开这个文件"), string.Empty, NoticeTone.Error);
                return;
            }

            if (!ids.Contains(id))
            {
                ids.Add(id);
            }

            combo.ItemsSource = Titles();
            index = ids.IndexOf(id);
            combo.SelectedIndex = index;
            settings.ExternalSound = id;
            SettingsService.Save();
            ReminderSound.Play(id, preview: true, limitSeconds: PublicLinkRules.SoundSeconds);
        };
        // 试听（mac AuditionButton，PLAN-v53）：放的是选着的那一声；「不响」时灰着
        var audition = SettingsUi.Audition(T("试听"), () => ReminderSound.Play(ids[index], preview: true, limitSeconds: PublicLinkRules.SoundSeconds));
        audition.IsEnabled = ids[index].Length > 0;
        combo.SelectionChanged += (_, _) => audition.IsEnabled = combo.SelectedIndex >= ids.Count || combo.SelectedIndex >= 0 && ids[combo.SelectedIndex].Length > 0;
        // mac 选文件面板上那句「…最多放 5 秒」（复查 C §7.2 #130）：FileOpenPicker 没有说明，写进这一行
        return AddCard(SettingsUi.Card(T("提示音"),
            T("网址里带 sound=1 的提示才响；自己选的音频（20 MB 以内）提示出来时最多放 {0} 秒", (int)PublicLinkRules.SoundSeconds), SettingsUi.Beside(audition, combo)));
    }
}
