// 设置 › 保持唤醒（PLAN-v20 K1，照 mac Settings/KeepAwakeTab.swift）。插件页、介绍页、「关于这个插件」在 SettingsWindow.Plugins.cs。
// 保持唤醒页：现在（状态、开始 / 停止、屏幕也不熄）｜ 定时（开关、星期、全天、开始 / 结束、一句话说法）｜ 关于这个插件。插件页顶上没有「启用」：
// 添加了才看得到这一页，页底统一一组「关于这个插件」（mac PluginAboutSection）。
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

    private void BuildKeepAwake()
    {
        SetPluginBack();
        AddHeader(PageHeader("keepAwake"));
        var settings = SettingsService.Current;

        _content.Children.Add(SettingsUi.Section(T("现在"), null,
            T("也能在托盘、主界面里开，或者在启动器里输入「awake 2小时」「保持唤醒 到18点」。重启电脑、退出 Kitty Tools 后不再保持。")));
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

        // 「屏幕」自己一组（mac KeepAwakeTab）
        _content.Children.Add(SettingsUi.Section(T("屏幕")));
        Anchor("keepAwake.display", AddToggle(T("屏幕也不熄"), T("关掉就只防系统睡眠，屏幕照常熄灭（后台下载、跑任务时省电）"), settings.KeepAwakeDisplay, isOn =>
        {
            settings.KeepAwakeDisplay = isOn;
            SettingsService.Save();
        }));

        // 定时（跟着这台电脑，不同步）
        _content.Children.Add(SettingsUi.Section(T("定时"), null,
            T("结束早于开始就是跨过半夜（22:00 到 2:00 管到第二天凌晨）。定时跟着这台电脑：跟着设置导出，不同步。")));
        var schedule = KeepAwakeHost.Schedule;
        void Store(KeepAwakeSchedule next)
        {
            settings.KeepAwakeSchedule = next.Encode();
            SettingsService.Save();
        }

        var summary = new TextBlock { TextWrapping = TextWrapping.Wrap, Opacity = 0.7, Margin = new Thickness(0, 4, 0, 0) };
        void Show(KeepAwakeSchedule current) => summary.Text = current.IsOn ? T("现在的定时：{0}", current.Summary) : T("定时关着");
        Anchor("keepAwake.schedule", AddToggle(T("按时段自动保持唤醒"), T("在时段里自动开始、出了时段自动停；手动开的那一段优先"), schedule.IsOn, isOn =>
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

        AddPluginAbout(Feature.KeepAwake);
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
}
