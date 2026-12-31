// 设置 › 保持唤醒（PLAN-v20 K1，照 mac Settings/KeepAwakeTab.swift）。插件页、介绍页、「关于这个插件」在 SettingsWindow.Plugins.cs。
// 保持唤醒页：现在（状态、时长 +「开始」/「停止」、屏幕也不熄）｜ 定时（开关、星期、全天、从 / 到）｜ 这些 App 开着时（exe 名单，
// PLAN-v45 R242）｜ 自动停（锁屏后停、电量低时停 + 阈值，PLAN-v56）｜ 关于这个插件。插件页顶上没有「启用」：
// 添加了才看得到这一页，页底统一一组「关于这个插件」（mac PluginAboutSection）。
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    /// <summary>保持唤醒页上「现在」那一行（状态变了就换字，页不重建）。</summary>
    private Border? _awakeStatus;
    private ContentControl? _awakeAction;
    private bool _awakeHooked;

    /// <summary>「现在」那一行右边此刻是不是「停止」（换了才换控件：每分钟刷字时焦点留在下拉、按钮上）。</summary>
    private bool _awakeShowsStop;

    /// <summary>「开始」用哪一档（KeepAwakePlan.Presets 的下标；默认 1 小时，同 mac KeepAwakeTab.preset）。</summary>
    private int _awakePreset = 1;

    private void BuildKeepAwake()
    {
        SetPluginBack();
        AddHeader(PageHeader("keepAwake"));
        var settings = SettingsService.Current;

        // 现在（mac KeepAwakeTab「现在」）：行名随状态换，副标题是还剩多久 / 电脑照常睡；没开时右边时长下拉（默认 1 小时）+「开始」，
        // 开着手动的一段时「停止」。开着这一页时每分钟刷一次「还剩」（mac TimelineView(.everyMinute)），换页、关窗时停（_pageStops）
        _content.Children.Add(Anchor("keepAwake.now", (FrameworkElement)SettingsUi.Section(T("现在"), null,
            T("也能在托盘、主界面里开，或者在启动器里输入「awake 2小时」「保持唤醒 到18点」。重启电脑、退出 Kitty Tools 后不再保持。"))));
        var action = new ContentControl { VerticalAlignment = VerticalAlignment.Center };
        var status = SettingsUi.Card(T("没在保持唤醒"), T("电脑照常睡、屏幕照常熄"), action);
        _awakeAction = action;
        _awakeStatus = status;
        _content.Children.Add(status);
        RefreshKeepAwake();
        var minute = DispatcherQueue.CreateTimer();
        minute.Interval = TimeSpan.FromMinutes(1);
        minute.Tick += (_, _) => RefreshKeepAwake();
        minute.Start();
        _pageStops.Add(minute.Stop);
        if (!_awakeHooked)
        {
            _awakeHooked = true;
            void Changed() => DispatcherQueue.TryEnqueue(() =>
            {
                if (_currentPage == "keepAwake")
                {
                    RefreshKeepAwake();
                }
            });
            KeepAwakeHost.Changed += Changed;
            _releases.Add(() => KeepAwakeHost.Changed -= Changed);
        }

        // 「屏幕」自己一组（mac KeepAwakeTab）
        _content.Children.Add(SettingsUi.Section(T("屏幕")));
        Anchor("keepAwake.display", AddToggle(T("屏幕也不熄"), T("关掉就只防系统睡眠，屏幕照常熄灭（后台下载、跑任务时省电）"), settings.KeepAwakeDisplay, isOn =>
        {
            settings.KeepAwakeDisplay = isOn;
            SettingsService.Save();
        }));

        // 定时（跟着这台电脑，不同步；mac KeepAwakeTab「定时」）：开关，下面星期（至少留一天）、全天、从、到；
        // 定时关着时下面几行变灰，全天时没有「从」「到」（拨回来淡入露出，不整页重建）
        _content.Children.Add(SettingsUi.Section(T("定时"), null,
            T("结束早于开始就是跨过半夜（22:00 到 2:00 管到第二天凌晨）。定时跟着这台电脑：跟着设置导出，不同步。")));
        var schedule = KeepAwakeHost.Schedule;
        var scheduleRows = new List<Border>();
        void Store(KeepAwakeSchedule next)
        {
            schedule = next;
            settings.KeepAwakeSchedule = next.Encode();
            SettingsService.Save();
        }

        Anchor("keepAwake.schedule", AddToggle(T("按时段自动保持唤醒"), T("在时段里自动开始、出了时段自动停；手动开的那一段优先"), schedule.IsOn, isOn =>
        {
            Store(schedule with { IsOn = isOn });
            foreach (var row in scheduleRows)
            {
                SetCardEnabled(row, isOn);
            }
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
            // 定时关着时整行一起变淡（mac disabledOpacity）：勾着的几天照旧是强调色，系统「停用」那一套是白字压浅灰，浅色下看不见
            toggle.Resources["ToggleButtonBackgroundCheckedDisabled"] = AccentFill();
            toggle.Resources["ToggleButtonForegroundCheckedDisabled"] = OnAccentInk();
            AutomationProperties.SetName(toggle, KeepAwakeSchedule.DayName(day));
            var weekday = day;
            toggle.Click += (_, _) =>
            {
                var set = schedule.Weekdays.ToHashSet();
                if (toggle.IsChecked == true)
                {
                    set.Add(weekday);
                }
                else if (set.Count > 1)
                {
                    set.Remove(weekday);
                }
                else
                {
                    // 至少留一天（mac WeekdayRow）：最后勾着的那天按不掉
                    toggle.IsChecked = true;
                    return;
                }

                Store(schedule with { Weekdays = set.OrderBy(value => value).ToArray() });
            };
            days.Children.Add(toggle);
        }

        scheduleRows.Add(AddCard(SettingsUi.Card(T("星期"), string.Empty, days)));

        TimePicker Picker(string name, int minutes)
        {
            // 精确到分钟（mac DatePicker .hourAndMinute）：别处、同步来的 9:03 不被改成 5 分钟一档
            var picker = new TimePicker { ClockIdentifier = "24HourClock", Time = TimeSpan.FromMinutes(minutes) };
            AutomationProperties.SetName(picker, name);
            return picker;
        }

        var start = Picker(T("从"), schedule.Start);
        var end = Picker(T("到"), schedule.End);
        var fromCard = SettingsUi.Card(T("从"), string.Empty, start);
        var toCard = SettingsUi.Card(T("到"), string.Empty, end);
        scheduleRows.Add(AddToggle(T("全天"), string.Empty, schedule.AllDay, isOn =>
        {
            Store(schedule with { AllDay = isOn });
            ShowRows(animate: false, (fromCard, !isOn), (toCard, !isOn));
        }));
        start.TimeChanged += (_, args) => Store(schedule with { Start = (int)args.NewTime.TotalMinutes % (24 * 60) });
        end.TimeChanged += (_, args) => Store(schedule with { End = (int)args.NewTime.TotalMinutes % (24 * 60) });
        fromCard.Visibility = toCard.Visibility = schedule.AllDay ? Visibility.Collapsed : Visibility.Visible;
        _content.Children.Add(fromCard);
        _content.Children.Add(toCard);
        scheduleRows.Add(fromCard);
        scheduleRows.Add(toCard);
        foreach (var row in scheduleRows)
        {
            SetCardEnabled(row, schedule.IsOn);
        }

        // 这些 App 开着时（PLAN-v45 R242，mac 第七轮体检 N7）：名单的样子同平滑滚动「在这些程序里停用」
        // 本 App 自己不进名单（它一直开着，等于一直保持唤醒；mac addApp 拦着）：「浏览 exe…」选了它的，加完重建这一页时就拿掉
        if (Path.GetFileName(Environment.ProcessPath) is { } own &&
            settings.KeepAwakeApps.RemoveAll(app => string.Equals(app, own, StringComparison.OrdinalIgnoreCase)) > 0)
        {
            SettingsService.Save();
        }

        AddAppList("keepAwake.apps", T("这些 App 开着时"),
            T("列表里的任何一个开着就保持唤醒，都退出了电脑照常睡；屏幕熄不熄照上面的「屏幕也不熄」。名单跟着这台电脑，不同步。"),
            () => settings.KeepAwakeApps, "keepAwake", T("还没有添加 App"), T("添加"));

        BuildKeepAwakeStops();

        AddPluginAbout(Feature.KeepAwake);
    }

    /// <summary>「自动停」（PLAN-v56，mac KeepAwakeTab.stopsSection）：锁屏后停（只在「屏幕也不熄」那一档起作用）、电量低时停（阈值几档，默认开）。</summary>
    private void BuildKeepAwakeStops()
    {
        var settings = SettingsService.Current;
        _content.Children.Add(SettingsUi.Section(T("自动停"), null,
            T("停的时候会提示为什么。手动开的那一段停了就不再回来；定时、App 开着时的那两样只是先停着，解锁、接上电源后接着保持唤醒。屏幕照常熄时熄屏就可能自己锁屏，所以锁屏只在「屏幕也不熄」开着时才停。因为电量低停了的，电量回到比设的高 2 个百分点或接上电源才接着来。节能模式在早一点的 Windows 里叫节电模式。合上笔记本的盖子照样会睡（看 设置 › 系统 › 电源 里「合上盖子时」），保持唤醒管不了。")));
        Anchor("keepAwake.stopOnLock", AddToggle(T("锁屏后停"), T("只在「屏幕也不熄」开着时起作用"), settings.KeepAwakeStopOnLock, isOn =>
        {
            settings.KeepAwakeStopOnLock = isOn;
            SettingsService.Save();
        }));

        // 一行里「电量低于」+ 选单 + 开关（mac SettingRow 里的 Picker、Toggle）；关着时选单停用、前面的字变灰
        var levels = KeepAwakePlan.BatteryThresholds;
        var label = new TextBlock { Text = T("电量低于"), VerticalAlignment = VerticalAlignment.Center };
        var level = SettingsUi.Combo(levels.Select(value => $"{value}%").ToArray(),
            Array.IndexOf(levels, KeepAwakePlan.Threshold(settings.KeepAwakeBatteryThreshold)), index =>
            {
                settings.KeepAwakeBatteryThreshold = levels[index];
                SettingsService.Save();
            }, T("电量低于"));
        level.MinWidth = 90;
        void EnableLevel(bool isOn)
        {
            level.IsEnabled = isOn;
            SettingsUi.Dim(label, !isOn);
        }

        var stop = SettingsUi.Toggle(settings.KeepAwakeStopOnLowBattery, isOn =>
        {
            settings.KeepAwakeStopOnLowBattery = isOn;
            SettingsService.Save();
            EnableLevel(isOn);
        }, T("电量低时停"));
        EnableLevel(settings.KeepAwakeStopOnLowBattery);
        Anchor("keepAwake.lowBattery", AddCard(SettingsUi.Card(T("电量低时停"), T("没接电源时，开着节能模式也停"),
            new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { label, level, stop } })));
    }

    /// <summary>
    /// 「现在」那一行（mac KeepAwakeTab）：行名「保持唤醒中 / 没在保持唤醒」、副标题还剩多久 /「自动停着 · 电量低于 20%」/「电脑照常睡、屏幕照常熄」；
    /// 右边开着手动的一段时「停止」，没开时时长下拉 +「开始」（换了才换控件，焦点在换掉的按钮上时挪到新的那颗上）。
    /// </summary>
    private void RefreshKeepAwake()
    {
        if (_awakeStatus is not { } status || _awakeAction is not { } action)
        {
            return;
        }

        var active = KeepAwakeHost.IsActive;
        var title = active ? T("保持唤醒中") : T("没在保持唤醒");
        var detail = active ? KeepAwakeHost.Status()
            : KeepAwakeHost.Paused is { } paused ? T("自动停着 · {0}", paused.Reason)
            : T("电脑照常睡、屏幕照常熄");
        // 行名是 SettingsUi.Card 字那一栏的第一行
        if (status.Child is Grid row && row.Children.Count > 0 && row.Children[0] is StackPanel text &&
            text.Children.Count > 0 && text.Children[0] is TextBlock heading)
        {
            heading.Text = title;
        }

        SettingsUi.SetDescription(status, detail);
        AutomationProperties.SetName(status, T("{0}，{1}", title, detail));
        var session = KeepAwakeHost.HasSession;
        if (action.Content is not null && session == _awakeShowsStop)
        {
            return;
        }

        var hadFocus = false;
        if (action.Content is not null && action.XamlRoot is { } root)
        {
            for (var node = FocusManager.GetFocusedElement(root) as DependencyObject; node is not null; node = VisualTreeHelper.GetParent(node))
            {
                if (ReferenceEquals(node, action))
                {
                    hadFocus = true;
                    break;
                }
            }
        }

        _awakeShowsStop = session;
        Control focus;
        if (session)
        {
            var stop = new Button { Content = T("停止") };
            stop.Click += (_, _) => KeepAwakeHost.End();
            focus = stop;
            action.Content = stop;
        }
        else
        {
            var presets = KeepAwakePlan.Presets;
            // 几档的名字存中文、显示时 T（开始时提示里的那一档也是翻过的）
            var length = SettingsUi.Combo(presets.Select(preset => T(preset.Title)).ToArray(), Math.Clamp(_awakePreset, 0, presets.Length - 1),
                index => _awakePreset = index, T("时长"));
            var begin = new Button { Content = T("开始") };
            AutomationProperties.SetName(begin, T("开始保持唤醒"));
            begin.Click += (_, _) =>
            {
                var (label, minutes) = presets[Math.Clamp(_awakePreset, 0, presets.Length - 1)];
                KeepAwakeHost.Begin(minutes is { } value ? DateTime.UtcNow.AddMinutes(value) : null, T(label));
            };
            focus = begin;
            action.Content = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { length, begin } };
        }

        if (hadFocus)
        {
            focus.Focus(FocusState.Keyboard);
        }
    }
}
