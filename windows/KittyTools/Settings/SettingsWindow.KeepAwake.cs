// 设置 › 保持唤醒（PLAN-v20 K1，照 mac Settings/KeepAwakeTab.swift）和 设置 › 插件（全部插件，PLAN-v28 D2；卡片同 K2 mac PluginCard）。
// 保持唤醒页：现在（状态、开始 / 停止、屏幕也不熄）｜ 定时（开关、星期、全天、开始 / 结束、一句话说法）｜ 这些 App 开着时（exe 名单，
// PLAN-v45 R242）｜ 移除插件。插件页顶上没有「启用」：
// 添加了才看得到这一页，页底统一一行「移除插件」（mac PluginRemoveSection）。
// 插件卡片：色块、名字、一句话、要的授权、后台做什么、添加 / 移除；从启动器「添加…插件」那一行来的，滚到那张卡、描两秒强调色（FocusPlugin）。
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    /// <summary>保持唤醒页上「现在」那一行（状态变了就换字，页不重建）。</summary>
    private Border? _awakeStatus;
    private ContentControl? _awakeAction;
    private bool _awakeHooked;

    /// <summary>从启动器来的：要描一圈强调色的那张插件卡（功能子页建好后找它）。</summary>
    private string? _focusPlugin;

    private void BuildKeepAwake()
    {
        _content.Children.Add(SettingsUi.BackButton(T("插件"), T("返回全部插件"), () => BuildPage("plugins")));
        _content.Children.Add(PageHeader("keepAwake"));
        var settings = SettingsService.Current;

        _content.Children.Add(SettingsUi.Section(T("现在")));
        _awakeAction = new ContentControl();
        _awakeStatus = SettingsUi.Card(T("保持唤醒"), T("没开"), _awakeAction);
        _content.Children.Add(Anchor("keepAwake.now", _awakeStatus));
        RefreshKeepAwake();
        if (!_awakeHooked)
        {
            _awakeHooked = true;
            KeepAwakeHost.Changed += () => DispatcherQueue.TryEnqueue(() =>
            {
                if (_currentPage == "keepAwake")
                {
                    RefreshKeepAwake();
                }
            });
        }

        Anchor("keepAwake.display", AddToggle(T("屏幕也不熄"), string.Empty, settings.KeepAwakeDisplay, isOn =>
        {
            settings.KeepAwakeDisplay = isOn;
            SettingsService.Save();
        }, T("关掉后只不让系统睡，屏幕照常按电源设置熄灭。")));

        // 定时（跟着这台电脑，不同步）
        _content.Children.Add(SettingsUi.Section(T("定时"), T("在这些时候自动保持唤醒；手动开的一段优先。跟着设置导出，不同步")));
        var schedule = KeepAwakeHost.Schedule;
        void Store(KeepAwakeSchedule next)
        {
            settings.KeepAwakeSchedule = next.Encode();
            SettingsService.Save();
        }

        var summary = new TextBlock { TextWrapping = TextWrapping.Wrap, Opacity = 0.7, Margin = new Thickness(0, 4, 0, 0) };
        void Show(KeepAwakeSchedule current) => summary.Text = current.IsOn ? T("现在的定时：{0}", current.Summary) : T("定时关着");
        Anchor("keepAwake.schedule", AddToggle(T("按时段自动保持唤醒"), T("到了时段就开、出了时段就停"), schedule.IsOn, isOn =>
        {
            schedule = schedule with { IsOn = isOn };
            Store(schedule);
            Show(schedule);
        }));

        var days = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        foreach (var day in KeepAwakeSchedule.Order)
        {
            var toggle = new ToggleButton
            {
                Content = KeepAwakeSchedule.ShortDayName(day),
                IsChecked = schedule.Weekdays.Contains(day),
                MinWidth = 36,
                Padding = new Thickness(6, 4, 6, 4),
            };
            AutomationProperties.SetName(toggle, KeepAwakeSchedule.DayName(day));
            var weekday = day;
            toggle.Click += (_, _) =>
            {
                var set = schedule.Weekdays.ToHashSet();
                if (toggle.IsChecked == true)
                {
                    set.Add(weekday);
                }
                else
                {
                    set.Remove(weekday);
                }

                schedule = schedule with { Weekdays = set.OrderBy(value => value).ToArray() };
                Store(schedule);
                Show(schedule);
            };
            days.Children.Add(toggle);
        }

        _content.Children.Add(SettingsUi.Card(T("星期"), T("勾上的那几天"), days));

        TimePicker Picker(string header, int minutes) => new()
        {
            Header = header,
            ClockIdentifier = "24HourClock",
            MinuteIncrement = 5,
            Time = TimeSpan.FromMinutes(minutes),
        };
        var start = Picker(T("开始"), schedule.Start);
        var end = Picker(T("结束（早于开始 = 到第二天）"), schedule.End);
        var times = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 12 };
        times.Children.Add(start);
        times.Children.Add(end);
        var timesCard = SettingsUi.Card(T("时段"), T("结束早于开始时算到第二天"), times, info: T("比如周五 22:00–2:00 管到周六凌晨。"));
        void Times()
        {
            start.IsEnabled = !schedule.AllDay;
            end.IsEnabled = !schedule.AllDay;
        }

        AddToggle(T("全天"), T("勾上的那几天整整 24 小时"), schedule.AllDay, isOn =>
        {
            schedule = schedule with { AllDay = isOn };
            Store(schedule);
            Show(schedule);
            Times();
        });
        start.TimeChanged += (_, args) =>
        {
            schedule = schedule with { Start = (int)args.NewTime.TotalMinutes % (24 * 60) };
            Store(schedule);
            Show(schedule);
        };
        end.TimeChanged += (_, args) =>
        {
            schedule = schedule with { End = (int)args.NewTime.TotalMinutes % (24 * 60) };
            Store(schedule);
            Show(schedule);
        };
        Times();
        _content.Children.Add(timesCard);
        Show(schedule);
        _content.Children.Add(summary);
        // 两段页脚进 ⓘ（mac 规格 §5.9 保持唤醒）
        var caveat = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, Margin = new Thickness(2, 0, 2, 4) };
        var caveatText = (TextBlock)SettingsUi.Footnote(T("合上盖子、重启以后照样会停"));
        caveatText.Margin = new Thickness(0);
        caveat.Children.Add(caveatText);
        caveat.Children.Add(SettingsUi.InfoButton(T("合上盖子、重启以后照样会停"),
            T("合上笔记本的盖子照样会睡（看 设置 › 系统 › 电源 里「合上盖子时」）。手动开的那一段不跨重启：Kitty Tools 退出、电脑重启后就停了。")));
        _content.Children.Add(caveat);

        // 这些 App 开着时（PLAN-v45 R242，mac 第七轮体检 N7）：名单的样子同平滑滚动「在这些程序里停用」
        _content.Children.Add(Anchor("keepAwake.apps", (FrameworkElement)SettingsUi.Section(T("这些 App 开着时"), null,
            T("列表里的任何一个开着就保持唤醒，都退出了电脑照常睡；屏幕熄不熄照上面的「屏幕也不熄」。名单跟着这台电脑，不同步。"))));
        // 本 App 自己不进名单（它一直开着，等于一直保持唤醒；mac addApp 拦着）：「浏览 exe…」选了它的，加完重建这一页时就拿掉
        if (Path.GetFileName(Environment.ProcessPath) is { } own &&
            settings.KeepAwakeApps.RemoveAll(app => string.Equals(app, own, StringComparison.OrdinalIgnoreCase)) > 0)
        {
            SettingsService.Save();
        }

        BuildExcludedApps(settings.KeepAwakeApps, "keepAwake", T("还没有添加 App"));

        AddPluginRemove(Feature.KeepAwake);
    }

    /// <summary>「现在」那一行：状态和右边的按钮（开着手动的一段时「停止」，没开时「开始」下拉几档）。</summary>
    private void RefreshKeepAwake()
    {
        if (_awakeStatus is not { } status || _awakeAction is not { } action)
        {
            return;
        }

        SettingsUi.SetDescription(status, KeepAwakeHost.IsActive
            ? T("正在保持唤醒 · {0}", KeepAwakeHost.Status())
            : T("没开：电脑照常按电源设置睡"));
        if (KeepAwakeHost.HasSession)
        {
            var stop = new Button { Content = T("停止") };
            stop.Click += (_, _) => KeepAwakeHost.End();
            action.Content = stop;
            return;
        }

        var begin = new DropDownButton { Content = T("开始") };
        AutomationProperties.SetName(begin, T("开始保持唤醒"));
        var menu = new MenuFlyout();
        foreach (var (title, minutes) in KeepAwakePlan.Presets)
        {
            // 几档的名字存中文、显示时 T（开始时提示里的那一档也是翻过的）
            var item = new MenuFlyoutItem { Text = T(title) };
            item.Click += (_, _) => KeepAwakeHost.Begin(minutes is { } value ? DateTime.UtcNow.AddMinutes(value) : null, T(title));
            menu.Items.Add(item);
        }

        begin.Flyout = menu;
        action.Content = begin;
    }

    /// <summary>插件页最底下那一行（mac PluginRemoveSection）：移除 = 关掉，设置和数据留着；正看着这一页就回到 通用 › 功能。</summary>
    private void AddPluginRemove(Feature plugin)
    {
        _content.Children.Add(SettingsUi.Section(T("插件")));
        var remove = new Button { Content = T("移除") };
        AutomationProperties.SetName(remove, T("移除「{0}」插件", Features.Title(plugin)));
        remove.Click += (_, _) =>
        {
            Features.Set(plugin, false);
            BuildPage("plugins");
        };
        _content.Children.Add(SettingsUi.Card(
            T("移除「{0}」插件", Features.Title(plugin)), T("不再出现在托盘、主界面、快捷键和启动器里，也不在后台运行；设置留着，再添加就回来"), remove));
    }

    /// <summary>
    /// 设置 › 插件（全部插件，PLAN-v28 D2，同 mac 0.10.3）：添加了的在上、没添加的在下，一行一张卡；添加了的点卡推进它那一页。
    /// </summary>
    private void BuildPluginsPage()
    {
        _content.Children.Add(PageHeader("plugins"));
        _content.Children.Add(SettingsUi.Section(T("全部插件"), null,
            T("新装时插件都没添加；从旧版升级上来的，原来开着的照旧添加着。添加了才出现在托盘、主界面、快捷键和启动器里；移除就是关掉，设置和数据留着，再添加就回来。")));
        foreach (var plugin in Features.Plugins.OrderBy(plugin => Features.IsOn(plugin) ? 0 : 1))
        {
            var (permission, background) = Features.PluginFacts(plugin);
            var added = Features.IsOn(plugin);
            var page = Features.Key(plugin);
            var button = new Button { Content = added ? T("移除") : T("添加") };
            AutomationProperties.SetName(button, added ? T("移除「{0}」插件", Features.Title(plugin)) : T("添加「{0}」插件", Features.Title(plugin)));
            button.Click += (_, _) =>
            {
                Features.Set(plugin, !added);
                RebuildSidebar();
                // 添加了直接打开它自己的设置页（PLAN-v29 G3，mac a200851e 产品体检 A4）；移除了留在全部插件
                BuildPage(added ? "plugins" : page);
            };
            // 同 mac PluginCard：名字后「已添加」、授权和后台各占一行（REVIEW R96）；添加了的点卡进它那一页
            var card = SettingsUi.Card(
                Features.Title(plugin),
                T("{0}\n授权　{1}\n后台　{2}", Features.Blurb(plugin), permission, background),
                button,
                added ? () => BuildPage(page) : (Action?)null,
                leading: KindTile.Create(FamilyForPage(page), Pages.First(entry => entry.Tag == page).Glyph, 20),
                tag: added ? T("已添加") : null);
            card.Tag = "plugin:" + page;
            _content.Children.Add(card);
        }
    }

    /// <summary>从启动器「添加…插件」来（mac SettingsNavigation.focusedPlugin）：打开全部插件，滚到那张卡，描两秒强调色。</summary>
    public void FocusPlugin(string key)
    {
        // 开着对话框时不换页（PLAN-v29 E5，同 OpenReminder）
        if (HasOpenPopups())
        {
            return;
        }

        _focusPlugin = key;
        BuildPage("plugins");
        if (_content.Children.OfType<Border>().FirstOrDefault(card => card.Tag as string == "plugin:" + key) is not { } target)
        {
            return;
        }

        _focusPlugin = null;
        var brush = target.BorderBrush;
        var thickness = target.BorderThickness;
        target.BorderBrush = new SolidColorBrush(Theme.AccentColor);
        target.BorderThickness = new Thickness(2);
        target.StartBringIntoView(new BringIntoViewOptions { VerticalAlignmentRatio = 0.3, AnimationDesired = false });
        var timer = DispatcherQueue.CreateTimer();
        timer.Interval = TimeSpan.FromSeconds(2);
        timer.IsRepeating = false;
        timer.Tick += (_, _) =>
        {
            target.BorderBrush = brush;
            target.BorderThickness = thickness;
        };
        timer.Start();
    }
}
