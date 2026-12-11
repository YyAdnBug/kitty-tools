// 设置 › 保持唤醒（PLAN-v20 K1，照 mac Settings/KeepAwakeTab.swift）和 设置 › 插件（全部插件，PLAN-v28 D2；卡片同 K2 mac PluginCard）。
// 保持唤醒页：现在（状态、开始 / 停止、屏幕也不熄）｜ 定时（开关、星期、全天、从 / 到）｜ 移除插件。插件页顶上没有「启用」：
// 添加了才看得到这一页，页底统一一行「移除插件」（mac PluginRemoveSection）。
// 插件卡片：色块、名字、一句话、要的授权、后台做什么、添加 / 移除；从启动器「添加…插件」那一行来的，滚到那张卡、描两秒强调色（FocusPlugin）。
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

    /// <summary>从启动器来的：要描一圈强调色的那张插件卡（功能子页建好后找它）。</summary>
    private string? _focusPlugin;

    private void BuildKeepAwake()
    {
        SetBack(T("插件"), T("返回全部插件"), () => BuildPage("plugins"));
        AddHeader(PageHeader("keepAwake"));
        var settings = SettingsService.Current;

        // 现在（mac KeepAwakeTab「现在」）：行名随状态换，副标题是还剩多久 / 电脑照常睡；没开时右边时长下拉（默认 1 小时）+「开始」，
        // 开着手动的一段时「停止」。开着这一页时每分钟刷一次「还剩」（mac TimelineView(.everyMinute)），换页时停（_pageStops）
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
        minute.Tick += (timer, _) =>
        {
            if (IsClosed)
            {
                timer.Stop();
                return;
            }

            RefreshKeepAwake();
        };
        minute.Start();
        _pageStops.Add(minute.Stop);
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

        // 定时（跟着这台电脑，不同步；mac KeepAwakeTab「定时」）：开关，下面星期（至少留一天）、全天、从、到；
        // 定时关着时下面几行变灰，全天时没有「从」「到」（拨回来淡入露出，不整页重建）
        _content.Children.Add(SettingsUi.Section(T("定时"), null,
            T("结束早于开始就是跨过半夜（22:00 到 2:00 管到第二天凌晨）。定时跟着这台电脑：跟着设置导出，不同步。合上笔记本的盖子照样会睡（看 设置 › 系统 › 电源 里「合上盖子时」）。")));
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
            fromCard.Visibility = toCard.Visibility = isOn ? Visibility.Collapsed : Visibility.Visible;
            // 开关带出的子行淡入（设置焕新 A7，mac revealsRows）
            Reveal(fromCard, toCard);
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

        AddPluginRemove(Feature.KeepAwake);
    }

    /// <summary>
    /// 「现在」那一行（mac KeepAwakeTab）：行名「保持唤醒中 / 没在保持唤醒」、副标题还剩多久 /「电脑照常睡、屏幕照常熄」；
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
        var detail = active ? KeepAwakeHost.Status() : T("电脑照常睡、屏幕照常熄");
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
        // 页头那一句：添加了几个（mac PluginsPage）
        AddHeader(PageHeader("plugins", T("添加了 {0} 个，共 {1} 个", Features.Plugins.Count(Features.IsOn), Features.Plugins.Count())));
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

        // 页底两行（mac PluginsPage）：功能的开关在哪、自己写小命令的脚本命令
        _content.Children.Add(new Border { Height = 8 });
        _content.Children.Add(SettingsUi.PushRow(T("功能"), T("剪贴板、启动器、翻译、截图、录制、便签这些的开关"), null, false, () => OpenFeaturesPage(true),
            leading: PushTile("general", "\uE80A")));
        _content.Children.Add(SettingsUi.PushRow(T("脚本命令"), T("想自己写个小命令，在启动器里跑"), null, false, () => OpenLauncherSubpage("scripts"),
            leading: PushTile("launcher", Glyphs.CommandPrompt)));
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
