// 设置 › 通用 › 其他 App 发来的提示（PLAN-v45 R241，照 mac Settings/ExternalNoticesPage.swift）：从「提示」一组最下面推进来。
// 开关（默认关，开着才登记 kittytools:// 网址）、提示音（选单同提醒：不响 / 系统的 / 自己选过的文件 / 选择文件…，选了就试听）、
// 来源（问过的程序和命令行，各一个开关、移除；关掉的不再显示，移除的下次发来时再问）、怎么发（例子能拷贝、字段说明）。
// 开关、名单、提示音是这台电脑自己的（不导出、不同步，同 mac 不注册默认值）。行为在 Shell/PublicLinks.cs。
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

    /// <summary>例子（cmd 里能直接跑；PowerShell 是 Start-Process 同一个网址）。</summary>
    private static string ExternalExample
        => $"start \"\" \"{PublicLinks.Scheme}://notify?title=Build%20done&level=success&sound=1\"";

    private void BuildExternalNotices()
    {
        var settings = SettingsService.Current;
        AddSubpageHeader("general", "external", ExternalSummary());
        Anchor("general.externalNotices", AddToggle(T("接收其他 App 发来的提示"), T("脚本、AI 工具跑完、出错、等你确认时，能把提示推到屏幕上"),
            settings.ExternalNotices, isOn =>
            {
                settings.ExternalNotices = isOn;
                SettingsService.Save();
                BuildPage("general");
            }, T("每个程序第一次发来时先问你；浏览器打开的不接收。只在开着时登记 kittytools:// 网址，关掉就删掉。")));
        Anchor("general.externalSound", AddExternalSound());

        _content.Children.Add(SettingsUi.Section(L10n.Id("external.sources", "来源")));
        var sources = settings.ExternalSources ?? new List<ExternalSource>();
        if (sources.Count == 0)
        {
            _content.Children.Add(SettingsUi.Card(T("还没有程序发来过提示"), string.Empty));
        }

        var now = DateTimeOffset.Now;
        foreach (var source in sources)
        {
            var key = source.Key;
            var title = source.Name ?? T("命令行");
            var seen = T("上次：{0}", SettingsSummary.Ago(DateTimeOffset.FromUnixTimeMilliseconds(source.LastSeen).ToLocalTime(), now));
            // 按 exe 路径认的：「上次」下面把位置也列出来（mac isUnsigned 时列位置）
            var detail = source.Path is { } path ? seen + "\n" + path : seen;
            var remove = new Button { Content = T("移除") };
            AutomationProperties.SetName(remove, T("移除「{0}」", title));
            remove.Click += (_, _) =>
            {
                PublicLinks.Forget(key);
                BuildPage("general");
            };
            var controls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
            controls.Children.Add(SettingsUi.Toggle(source.Allowed, isOn =>
            {
                PublicLinks.SetAllowed(key, isOn);
                // 页头「允许了 N 个」跟上
                BuildPage("general");
            }, title));
            controls.Children.Add(remove);
            // 前面是程序的图标（mac 来源的图标），命令行是命令提示符
            FrameworkElement leading;
            if (source.Path is { } exe)
            {
                var icon = new Border
                {
                    Width = 24,
                    Height = 24,
                    VerticalAlignment = VerticalAlignment.Center,
                    Child = new FontIcon { Glyph = Glyphs.App, FontSize = 16, Foreground = Theme.SecondaryText() },
                };
                _ = LoadAppIconAsync(icon, exe);
                leading = icon;
            }
            else
            {
                leading = KindTile.Create("general", Glyphs.CommandPrompt, 24);
            }

            _content.Children.Add(SettingsUi.Card(title, detail, controls, leading: leading));
        }

        if (sources.Count > 0)
        {
            _content.Children.Add(SettingsUi.Footnote(T("关掉的不再显示；移除的下次发来时再问。")));
        }

        _content.Children.Add(Anchor("general.externalFormat", (FrameworkElement)SettingsUi.Section(T("怎么发"))));
        var copy = new Button { Content = T("拷贝") };
        copy.Click += (_, _) =>
        {
            if (ClipboardWriter.WriteText(ExternalExample))
            {
                ClipboardService.Instance?.MarkOwnWrite();
                ClipboardService.Instance?.Store.RecordOwnText(ExternalExample);
            }
        };
        var example = new TextBlock
        {
            Text = ExternalExample,
            FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Cascadia Mono, Consolas"),
            TextWrapping = TextWrapping.Wrap,
            IsTextSelectionEnabled = true,
            VerticalAlignment = VerticalAlignment.Center,
        };
        var row = new Grid { ColumnSpacing = 12 };
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        row.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        row.Children.Add(example);
        Grid.SetColumn(copy, 1);
        row.Children.Add(copy);
        _content.Children.Add(Card(row));
        _content.Children.Add(SettingsUi.Footnote(T("title 必填；可选 body、level（info / success / warning / error）、duration（2–30 秒）、sound（1 响上面选的声音，也可以写一个声音的名字）、openUrl（点一下打开的网页）。PowerShell 里写 Start-Process 加同一个网址。")));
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
        var controls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center, Children = { audition, combo } };
        // mac 选文件面板上那句「…最多放 5 秒」（复查 C §7.2 #130）：FileOpenPicker 没有说明，写进这一行
        return AddCard(SettingsUi.Card(T("提示音"),
            T("网址里带 sound=1 的提示才响；自己选的音频（20 MB 以内）提示出来时最多放 {0} 秒", (int)PublicLinkRules.SoundSeconds), controls));
    }
}
