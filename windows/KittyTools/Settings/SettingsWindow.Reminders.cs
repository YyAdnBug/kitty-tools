// 设置 › 提醒（PLAN-v12 N6，照 mac Settings/RemindersTab.swift + ReminderDetail.swift）：提醒列表（每行 = 表情的静止画面 + 标题 +
// 一行摘要「工作日 9:00–18:00 每 60 分钟 · 轻提醒」+ 开关；点一行编辑，右键 编辑… / 上移 / 下移 / 删除，组标题右边「＋」新提醒 / 恢复示例提醒）｜
// 「稍后」推多久 ｜ 关于这个插件（PLAN-v44 复查起提醒是插件，照 mac：从 设置 › 插件 推进来、页头没有总开关）。编辑是一张对话框：标题、说明、图标、什么时候（一次 / 每周 / 每月 / 间隔）、怎么提醒（+ 全屏多久自己收 / 进哪个状态）、声音、催促。
// 下一次什么时候响写在每行的摘要里不写（mac 也只写规则）；启动器「提醒 …」、托盘「提醒」子菜单另有入口（第 6 批）。
// 还没存的一条（mac ReminderDetail 的 fresh：「+」›「新提醒」、空列表的「新建提醒」、启动器「提醒 每天9点 吃药」认出的重复提醒）：
// 照它推进详情页，页头行尾一颗「添加」；第一次改动、或点「添加」才进列表（mac Reminder.saving），没改就离开的不留（PLAN-v44 复查提醒 1、2）。
// 状态屏插件没添加时「进入状态屏」那一档灰着、旁边品牌粉「添加状态屏」（PLAN-v29 E4，mac P6）。
// 「开会、通话时」一节（PLAN-v45 块 7 复查，mac RemindersTab 的 FocusSection，mac 6e454d02 N6）：Windows 认不出专注模式，mac 的
// 「专注模式开着时，到点的提醒」+「开会、通话时也算专注模式」合成一个选单「开会、通话时，到点的提醒」（只挂在顶部胶囊上 / 先不提醒、开完再响 /
// 照常提醒），下面一句「现在：…」；详情页「提醒方式」最后一行「开会、通话时也照常提醒」（mac「专注模式时也照常提醒」，同一个字段）。
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;
using Microsoft.Windows.Storage.Pickers;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    /// <summary>推进到详情页、还没存的那一条（PLAN-v29 E1，mac fresh）：第一次改动或点「添加」时进列表、这里清掉；没改就回列表的扔掉。</summary>
    private Reminder? _pendingReminder;

    private void BuildReminders()
    {
        SetPluginBack();
        AddHeader(PageHeader("reminders"));
        var settings = SettingsService.Current;
        var reminders = Reminders.Load(settings.Reminders);
        _shownReminders = settings.Reminders;
        // 详情页（PLAN-v23 E1）：那一条还在就推进它，不在了（被删、同步换掉）回列表
        if (_detail is { Page: "reminders" } open)
        {
            if (_pendingReminder is { } pending && pending.Id == open.Id)
            {
                ClearPage();
                BuildReminderDetail(pending, unsaved: true);
                return;
            }

            if (reminders.FirstOrDefault(item => item.Id == open.Id) is { } shown)
            {
                ClearPage();
                BuildReminderDetail(shown);
                return;
            }

            _detail = null;
        }

        _pendingReminder = null;

        void Persist(List<Reminder> next)
        {
            // 页面开着时列表被换了（同步过来的、启动器 / 托盘新建的、一次性的响完删掉的；同网页搜索 E19）：别拿建页时那份盖掉。
            if (!ReferenceEquals(settings.Reminders, _shownReminders))
            {
                NoticeHost.Show(T("提醒列表刚变过"), T("这一页换成了最新的，再改一次"), NoticeTone.Warning);
                BuildPage("reminders");
                return;
            }

            settings.Reminders = Reminders.Sanitized(next);
            SettingsService.Save();
            BuildPage("reminders");
        }

        // 新建 = 推进一条还没存的（mac open(fresh:)，PLAN-v44 复查提醒 1）：第一次改动或点页头的「添加」才进列表，没改就离开不留
        void OpenFresh()
        {
            var fresh = Reminders.New(DateTime.UtcNow, TimeZoneInfo.Local);
            _pendingReminder = fresh;
            OpenDetail("reminders", fresh.Id);
        }

        // 「+」在组标题右边、空着也在（PLAN-v53，mac 拍板 5）；点一行就推进去，没有「−」：删除在详情页、右键、键盘 Delete
        var isFull = reminders.Count >= Reminders.MaxCount;
        var add = new Button { IsEnabled = !isFull };
        AutomationProperties.SetName(add, T("添加提醒"));
        // 提示同 mac：平时「添加提醒」，满了说上限（PLAN-v44 复查提醒 8）
        ToolTipService.SetToolTip(add, isFull ? T("最多 {0} 条提醒", Reminders.MaxCount) : T("添加提醒"));
        var menu = new MenuFlyout { Placement = FlyoutPlacementMode.BottomEdgeAlignedRight };
        var create = new MenuFlyoutItem { Text = T("新提醒") };
        create.Click += (_, _) => OpenFresh();
        var restore = new MenuFlyoutItem { Text = T("恢复示例提醒"), IsEnabled = Reminders.MissingExamples(reminders).Count > 0 };
        restore.Click += (_, _) => Persist(Reminders.RestoringExamples(reminders));
        menu.Items.Add(create);
        menu.Items.Add(new MenuFlyoutSeparator());
        menu.Items.Add(restore);
        add.Flyout = menu;
        // ⓘ 照 mac 原句（右键、拖动是列表本身的操作，读屏提示里有，不写进说明）
        _content.Children.Add(Anchor("reminders.list", (FrameworkElement)SettingsUi.Section(T("提醒"), null,
            T("点一行编辑，右边的开关暂停或打开那一条。一次性的提醒点了「知道了」就从列表里拿掉。"),
            ListEditBar(T("提醒（拖动排序）"), add))));
        if (reminders.Count == 0)
        {
            // 整个列表空着：探头猫 + 正中的按钮（设置焕新 A6，mac RemindersTab 的 EmptyIllustration）
            var first = SettingsUi.TintButton(T("新建提醒"));
            first.Click += (_, _) => OpenFresh();
            var examples = SettingsUi.TintButton(T("恢复示例提醒"));
            examples.Click += (_, _) => Persist(Reminders.RestoringExamples(reminders));
            _content.Children.Add(SettingsUi.EmptyList(T("还没有提醒"), T("定个时间，到点在屏幕上提醒你"), first, examples));
        }

        // 拖动排序、键盘 Enter / Delete / Alt + ↑↓（PLAN-v23 L1，mac RemindersTab 的 List .onMove / onDeleteCommand）
        if (reminders.Count > 0)
        {
            var reminderRows = reminders.Select((_, index) => ReminderRow(reminders, index, Persist)).ToList();
            _content.Children.Add(ReorderableList(reminderRows, T("提醒（拖动排序）"), order => Persist(order.Select(index => reminders[index]).ToList())));
        }

        // 页脚只留状态那句（PLAN-v28 X6：满了）
        if (isFull)
        {
            _content.Children.Add(SettingsUi.Footnote(T("最多 {0} 条，已经满了，删掉一条才能再加。", Reminders.MaxCount)));
        }

        // 图标（R107，mac RemindersTab「图标」）：自动下载动画表情，和状态屏页那一行是同一个设置（说明在那一行的 ⓘ 里，同 mac）
        _content.Children.Add(SettingsUi.Section(T("图标")));
        AddEmojiPackToggle();

        // 到点之后（mac RemindersTab「到点之后」，REVIEW R102）
        _content.Children.Add(SettingsUi.Section(T("到点之后"), null,
            T("电脑睡着、锁着屏、在状态屏里，或者没打开 Kitty 时到点的提醒，晚 5 分钟以内的照常提醒，更晚的回来后合成一条告诉你。每隔一阵的提醒：离开电脑满 5 分钟（锁屏、睡眠、没碰键盘鼠标都算）算休息过了，回来重新数。正在录屏录音时边框和全屏都降成提示、也不出声。")));
        Anchor("reminders.snooze", AddCombo(T("「稍后」推多久"), T("提醒到点后点「稍后」，过这么久再提醒一次"),
            Reminders.SnoozeChoices.Select(minutes => T("{0} 分钟", minutes)).ToArray(),
            Math.Max(0, Array.IndexOf(Reminders.SnoozeChoices, settings.RemindersSnoozeMinutes)),
            index =>
            {
                settings.RemindersSnoozeMinutes = Reminders.SnoozeChoices[index];
                SettingsService.Save();
            }));

        // 开会、通话时（mac FocusSection；两个键合成一个选单，Core ReminderCalls.Setting / Choose）
        _content.Children.Add(SettingsUi.Section(T("开会、通话时"), null,
            T("别的程序正在用麦克风时算在开会（看的是 设置 › 隐私和安全性 › 麦克风 里记的使用情况，不听声音），挂断后约 25 秒才算开完；Kitty Tools 自己录屏、录音不算。挂在顶部胶囊上的提醒，开完后一起弹一次。提示不在屏幕顶部、或者关了顶部胶囊的「一小时内的提醒倒数」时挂不上，照常弹出、不出声。要紧的提醒在它的详情里打开「开会、通话时也照常提醒」。")));
        var callChoice = ReminderCalls.Setting(settings.RemindersDuringCalls, settings.RemindersDuringFocus);
        var callCard = AddCombo(T("开会、通话时，到点的提醒"), ReminderCenter.CallStatus(),
            new[] { T("只挂在顶部胶囊上"), T("先不提醒，开完再响"), T("照常提醒") },
            Math.Max(0, Array.IndexOf(ReminderCalls.Styles, callChoice)),
            index =>
            {
                var (duringCalls, style) = ReminderCalls.Choose(ReminderCalls.Styles[index], settings.RemindersDuringFocus);
                settings.RemindersDuringCalls = duringCalls;
                settings.RemindersDuringFocus = style ?? ReminderCalls.Light;
                SettingsService.Save();
            });
        Anchor("reminders.calls", callCard);
        // 「现在：…」跟着开会开完变（mac 的设置页是观察着的）：这一页开着时每 5 秒现读一次，换页就停
        var callTicks = DispatcherQueue.CreateTimer();
        callTicks.Interval = TimeSpan.FromSeconds(5);
        callTicks.Tick += (_, _) =>
        {
            if (_currentPage != "reminders" || _detail is not null || !callCard.IsLoaded)
            {
                callTicks.Stop();
                return;
            }

            SettingsUi.SetDescription(callCard, ReminderCenter.CallStatus());
        };
        callTicks.Start();
        AddPluginAbout(Feature.Reminders);
    }

    /// <summary>一行提醒：表情（没选的是家族色块）+ 标题 + 摘要 + 开关 + ›（mac ReminderListRow：› 只是提示能推进）；点一下编辑，右键 编辑… / 上移 / 下移 / 删除。</summary>
    private Border ReminderRow(List<Reminder> reminders, int index, Action<List<Reminder>> persist)
    {
        var reminder = reminders[index];
        var dark = Theme.EffectiveTheme == ElementTheme.Dark;
        FrameworkElement leading = reminder.Symbol.Length > 0
            ? StatusEmoji.Still(reminder.Symbol, 24, dark)
            : KindTile.Create("reminders", FeatureIcons.Reminders, 24);
        var statusTitle = reminder.Alert == Reminder.Status
            ? (StatusScreenHost.Presets.FirstOrDefault(preset => preset.Id == reminder.StatusID) ?? StatusScreenHost.Presets.FirstOrDefault()) is { } shown
                ? StatusPresets.DisplayTitle(shown) // 自带的状态按界面语言显示（PLAN-v37 E 的 StatusPresets.DisplayTitle）
                : null
            : null;

        void EditAsync() => OpenDetail("reminders", reminder.Id);

        async Task RemoveAsync()
        {
            if (!Reminders.IsPristine(reminder))
            {
                var dialog = new ContentDialog
                {
                    RequestedTheme = Theme.ElementTheme,
                    Title = T("删除「{0}」？", Reminders.DisplayTitle(reminder)),
                    Content = T("自己加的、改过的提醒删掉就找不回来了。"),
                    PrimaryButtonText = T("删除"),
                    CloseButtonText = T("取消"),
                    DefaultButton = ContentDialogButton.Close,
                    XamlRoot = _content.XamlRoot,
                };
                if (await dialog.ShowAsync() != ContentDialogResult.Primary)
                {
                    return;
                }
            }

            persist(Reminders.Removing(reminder.Id, reminders));
        }

        var toggle = SettingsUi.Toggle(reminder.IsOn, isOn =>
        {
            var next = reminder.Copy();
            next.IsOn = isOn;
            persist(Reminders.Updating(reminders, next));
        }, T("「{0}」开着", Reminders.DisplayTitle(reminder)));
        // 开关后面照样画 ›（PLAN-v44 复查提醒 6）：Card 有控件时不画箭头，这里自己并排放
        var chevron = new FontIcon { Glyph = Glyphs.ChevronRight, FontSize = 12, Foreground = Theme.SecondaryText() };
        AutomationProperties.SetAccessibilityView(chevron, Microsoft.UI.Xaml.Automation.Peers.AccessibilityView.Raw);
        var trailing = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center, Children = { toggle, chevron } };
        var card = SettingsUi.Card(
            Reminders.DisplayTitle(reminder), Reminders.Summary(reminder, DateTime.UtcNow, TimeZoneInfo.Local, statusTitle), trailing, EditAsync,
            leading: leading);
        AutomationProperties.SetHelpText(card, T("点一下或按 Enter 编辑；拖动或 Alt + 上下箭头排序；Delete 删除；右键有上移、下移和删除"));
        var menu = new MenuFlyout();
        void Add(string text, bool enabled, Action action)
        {
            var item = new MenuFlyoutItem { Text = text, IsEnabled = enabled };
            item.Click += (_, _) => action();
            menu.Items.Add(item);
            // 列表里键盘也能用（PLAN-v23 L1）：Delete 删、Alt + ↑ / ↓ 挪，同右键菜单
            SettingsUi.RememberAction(card, text, enabled, action);
        }

        Add(T("编辑…"), true, EditAsync);
        menu.Items.Add(new MenuFlyoutSeparator());
        Add(T("上移"), index > 0, () => persist(Reminders.Moving(reminder.Id, -1, reminders)));
        Add(T("下移"), index < reminders.Count - 1, () => persist(Reminders.Moving(reminder.Id, 1, reminders)));
        menu.Items.Add(new MenuFlyoutSeparator());
        Add(Reminders.IsPristine(reminder) ? T("删除") : T("删除…"), true, () => _ = RemoveAsync());
        card.ContextFlyout = menu;
        return card;
    }

    /// <summary>打开某一条的详情（REVIEW R100，mac openReminder）。ShowPage 之后调；找不到那一条（刚被删）时只停在列表。</summary>
    internal void OpenReminder(string id)
    {
        // 开着对话框（删除确认、编辑）时不推（PLAN-v29 E5，mac 1df3d20b）：推进去会把底下那页连同对话框一起换掉
        if (_currentPage == "reminders" && !HasOpenPopups() && Reminders.Load(SettingsService.Current.Reminders).Any(item => item.Id == id))
        {
            OpenDetail("reminders", id);
        }
    }

    /// <summary>推进一条还没存的（PLAN-v29 E1，mac openNewReminder）。ShowPage 之后调；开着对话框时不推（E5）。</summary>
    internal void OpenNewReminder(Reminder draft)
    {
        if (_currentPage != "reminders" || HasOpenPopups())
        {
            return;
        }

        _pendingReminder = draft;
        OpenDetail("reminders", draft.Id);
    }

    /// <summary>
    /// 一条提醒的详情页（PLAN-v23 E1 + REVIEW R101，照 mac ReminderDetail 的分组表单）：页头写标题和下一次 / 有问题的橙字；
    /// 标题、说明、图标 ｜ 时间（重复 = 一次 / 每天 / 工作日 / 每周 / 每月 / 每隔一阵，各带一句页脚）｜ 提醒方式 ｜ 声音和催促 ｜ 删除。
    /// 改了就存（SaveDetailSoon）；标题空着时页头橙字、存的标题留原来的。unsaved（mac fresh）：还没存的那一条，页头行尾「添加」、没有删除；
    /// 第一次改动时进列表（mac Reminder.saving），之后同存好的一样。
    /// </summary>
    private void BuildReminderDetail(Reminder stored, bool unsaved = false)
    {
        var zone = TimeZoneInfo.Local;
        var draft = stored.Copy();
        var ready = false;
        // 标题空着时存的是最后一次有字的标题（mac 每改一下就存，留下的就是它）
        var lastTitle = stored.Title;
        var schedule = draft.Schedule;
        var dark = Theme.EffectiveTheme == ElementTheme.Dark;
        var headerIcon = new ContentControl { Width = 40, Height = 40, VerticalAlignment = VerticalAlignment.Center };
        Button? addButton = null;
        if (unsaved)
        {
            // 还没存的：页头行尾一颗品牌色「添加」（mac DetailHeader trailing 的 BrandButtonStyle），点了存进列表、回列表；没有「取消」，返回就不留
            addButton = new Button { Content = T("添加"), Style = Theme.Style("AccentButtonStyle"), CornerRadius = new CornerRadius(16) };
            addButton.Click += (_, _) => AddPendingReminder();
        }

        var (rename, hint) = AddDetailHeader(T("提醒"), Reminders.DisplayTitle(stored), headerIcon, addButton);

        // 没改过的示例提醒显示翻好的，不动它就照存的中文留着（同状态屏的详情、mac：只翻显示）
        var shownTitle = Reminders.DisplayTitle(draft);
        var shownDetail = Reminders.DisplayDetail(draft) ?? string.Empty;
        var title = new TextBox { Text = shownTitle, PlaceholderText = T("如 喝水"), MaxLength = Reminders.MaxTitle };
        var detail = new TextBox { Text = shownDetail, PlaceholderText = T("可不填"), MaxLength = Reminders.MaxDetail };
        var titleRow = DetailRow(T("标题"), title, info: T("到点时那条提示、全屏和状态屏上写的就是这一行。"));
        var noteRow = DetailRow(T("说明"), detail, info: T("写在标题下面一行，字小一点。"));

        // 图标格子（同状态屏）：「无」+ 28 个表情 +「动画表情」（R107）+「系统表情」（PLAN-v16 E1）。
        var iconButtons = new List<(string Id, Button Button)>();
        // 「动画表情」「系统表情」两格画的是选着的那个：选中一变就重画（R107 审查）
        var cellRefreshers = new List<Action>();
        // 选了图标也要存：Refresh 在下面才建好，先挂一个空的，建好后换成它；「提醒方式」那几张大卡上画着这条的图标，跟着重画
        Action changed = static () => { };
        Action redrawAlerts = static () => { };
        var icons = new VariableSizedWrapGrid { Orientation = Orientation.Horizontal, MaximumRowsOrColumns = 7, ItemWidth = 44, ItemHeight = 44 };
        var (iconRow, showPreview) = IconPicker(icons);
        void SelectIcon(string id)
        {
            draft.Symbol = id;
            headerIcon.Content = id.Length > 0 ? StatusEmoji.Still(id, 40, dark) : KindTile.Create("reminders", FeatureIcons.Reminders, 40);
            showPreview(id);
            redrawAlerts();
            changed();
            foreach (var refresh in cellRefreshers)
            {
                refresh();
            }

            foreach (var (value, button) in iconButtons)
            {
                button.BorderBrush = new SolidColorBrush(EmojiChoice.Selected(value, id) ? Theme.AccentColor : Colors.Transparent);
            }
        }

        foreach (var id in new[] { string.Empty }.Concat(StatusEmojiCatalog.Choices.Select(choice => choice.Id)))
        {
            var button = new Button
            {
                Width = 40,
                Height = 40,
                Padding = new Thickness(4),
                BorderThickness = new Thickness(2),
                Content = id.Length == 0
                    ? new TextBlock { Text = T("无"), FontSize = Theme.Size.Caption, HorizontalAlignment = HorizontalAlignment.Center }
                    : StatusEmoji.Still(id, 28, dark),
            };
            AutomationProperties.SetName(button, id.Length == 0 ? T("不要图标") : T("图标：{0}", StatusEmojiCatalog.Name(id)));
            var captured = id;
            button.Click += (_, _) => SelectIcon(captured);
            iconButtons.Add((id, button));
            icons.Children.Add(button);
        }

        // 倒数第二格「动画表情」（R107）：动画表情包里挑，第一次用到时下载
        if (AnimatedEmojiPicker.Create(() => draft.Symbol, SelectIcon, dark) is { } animatedEmoji)
        {
            iconButtons.Add((AnimatedEmojiPicker.Key, animatedEmoji.Button));
            cellRefreshers.Add(animatedEmoji.Refresh);
            icons.Children.Add(animatedEmoji.Button);
        }

        // 最后一格「系统表情」：从系统的表情面板挑任意一个（PLAN-v16 E1）
        var otherEmoji = EmojiChoice.Create(() => draft.Symbol, SelectIcon);
        iconButtons.Add((EmojiChoice.Key, otherEmoji.Button));
        cellRefreshers.Add(otherEmoji.Refresh);
        icons.Children.Add(otherEmoji.Button);

        // 时间（REVIEW R101，mac ScheduleSection）：重复 = 一次 / 每天 / 工作日 / 每周 / 每月 / 每隔一阵；存的照旧是四种，每天、工作日是勾满 / 勾一到五的每周。
        // 时刻精确到分钟（mac 的选择器只到分钟、没有 5 分钟一档；同步来的 9:03 原样显示、不被改，PLAN-v44 复查提醒 5）
        var kind = new ComboBox { ItemsSource = ReminderRepeats.All.Select(ReminderRepeats.Title).ToList(), MinWidth = 160 };
        kind.SelectedIndex = Array.IndexOf(ReminderRepeats.All, ReminderRepeats.Of(schedule));
        var onceLocal = schedule.Date > ReminderTime.DistantPast
            ? ReminderMath.Local(ReminderTime.ToUtc(schedule.Date), zone)
            : ReminderMath.Local(DateTime.UtcNow.AddHours(1), zone);
        // 一次性的日期有下限（mac in: earliestPick...）：年份从今年起，选到比下一个整分还早的夹回那一刻（ClampOnce）
        // （存着的是更早年份的那条也照原样显示：下限不晚于它，不然选择器会把它改掉）
        var date = new DatePicker
        {
            Date = new DateTimeOffset(onceLocal.Date),
            MinYear = new DateTimeOffset(new DateTime(Math.Min(onceLocal.Year, DateTime.Now.Year), 1, 1)),
        };
        AutomationProperties.SetName(date, T("日期和时间"));
        var time = new TimePicker { ClockIdentifier = "24HourClock" };
        // 时间不带秒（PLAN-v26 E3，mac cdbe9dad）：新建的一次性默认是一小时后，去掉秒
        time.Time = schedule.Kind == ReminderSchedule.Once
            ? TimeSpan.FromMinutes(Math.Floor(onceLocal.TimeOfDay.TotalMinutes))
            : TimeSpan.FromMinutes(schedule.Time);
        var until = new TimePicker { ClockIdentifier = "24HourClock" };
        until.Time = TimeSpan.FromMinutes(schedule.Until % 1440);
        var monthDay = new ComboBox { ItemsSource = Enumerable.Range(1, 31).Select(day => T("{0} 号", day)).ToList(), MinWidth = 120 };
        monthDay.SelectedIndex = Math.Clamp(schedule.Day, 1, 31) - 1;
        var every = new ComboBox { ItemsSource = ReminderSchedule.EveryChoices.Select(ReminderRepeats.EveryTitle).ToList(), MinWidth = 120 };
        every.SelectedIndex = Math.Max(0, Array.IndexOf(ReminderSchedule.EveryChoices, schedule.Every));
        var days = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4 };
        var dayToggles = new List<(int Day, ToggleButton Button)>();
        // 单字的星期用显式键（同一个「一」「日」在别处意思不一样，PLAN-v37 §3）；读屏念全名
        foreach (var (day, name, spoken) in new[]
                 {
                     (2, L10n.Id("reminders.day.2", "一"), L10n.Id("reminders.dayName.2", "星期一")),
                     (3, L10n.Id("reminders.day.3", "二"), L10n.Id("reminders.dayName.3", "星期二")),
                     (4, L10n.Id("reminders.day.4", "三"), L10n.Id("reminders.dayName.4", "星期三")),
                     (5, L10n.Id("reminders.day.5", "四"), L10n.Id("reminders.dayName.5", "星期四")),
                     (6, L10n.Id("reminders.day.6", "五"), L10n.Id("reminders.dayName.6", "星期五")),
                     (7, L10n.Id("reminders.day.7", "六"), L10n.Id("reminders.dayName.7", "星期六")),
                     (1, L10n.Id("reminders.day.1", "日"), L10n.Id("reminders.dayName.1", "星期日")),
                 })
        {
            var toggle = new ToggleButton { Content = name, IsChecked = schedule.Days.Contains(day), MinWidth = 36, Padding = new Thickness(6, 4, 6, 4) };
            AutomationProperties.SetName(toggle, spoken);
            dayToggles.Add((day, toggle));
            days.Children.Add(toggle);
        }

        // 每隔一阵的「全天」（mac）：开着 = 0:00–24:00，关上回到 9:00–18:00
        var allDay = new ToggleSwitch { IsOn = ReminderRepeats.IsAllDay(schedule) };
        var kindRow = DetailRow(T("重复"), kind);
        var monthDayRow = DetailRow(T("每月几号"), monthDay);
        var everyRow = DetailRow(T("每隔"), every);
        var daysRow = DetailRow(T("星期"), days);
        var allDayRow = DetailRow(T("全天"), allDay);
        // 一次的「日期和时间」、每周 / 每月的「时间」、每隔一阵的「从」是同一行（时刻选择器只有一个），名字跟着换
        var timeRow = DetailRow(T("时间"), new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, Children = { date, time } });
        // 「到」早于「从」的跨过半夜、算到第二天（E2，mac U10）：副标题写「第二天」
        var untilRow = DetailRow(T("到"), until);
        var timeNote = (TextBlock)SettingsUi.Footnote(string.Empty);

        // 怎么提醒
        var alerts = Reminders.AlertChoices(draft.Alert, Features.IsOn(Feature.StatusScreen));
        // 提醒方式是整行铺开的几张大卡（PLAN-v53，mac .largeCards：这一页最要紧的样子），名字下面那句随选项换；声音同 mac 的分段
        var alert = DetailCards(T("提醒方式"), index => Reminders.AlertExplanation(alerts[index]), alerts.Select(Reminders.AlertTitle).ToArray(),
            (index, width) => Thumbnails.ReminderAlert(alerts[index], draft.Symbol, draft.Detail is not null, SettingsService.Current.NoticePosition == "top", width),
            Array.IndexOf(alerts, draft.Alert), out redrawAlerts);
        // 状态屏插件没添加（PLAN-v29 E4，mac P6）：分段里没有「进入状态屏」，下面一行灰字 + 品牌粉「添加状态屏」，添加后留在这一页
        Border? statusOff = null;
        if (!Features.IsOn(Feature.StatusScreen))
        {
            var turnOn = new Button { Content = T("添加状态屏"), Style = Theme.Style("AccentButtonStyle") };
            turnOn.Click += (_, _) =>
            {
                Features.Set(Feature.StatusScreen, true);
                BuildPage("reminders");
            };
            statusOff = DetailRow(Reminders.AlertTitle(Reminder.Status), turnOn);
            // 名字是次要字色（mac 灰着的那一档）
            if (RowHeading(statusOff) is { } offTitle)
            {
                offTitle.Foreground = Theme.SecondaryText();
            }
        }

        var alertNote = (TextBlock)SettingsUi.Footnote(string.Empty);
        // 要紧的穿过开会（PLAN-v45，mac「专注模式时也照常提醒」，同一个字段 DuringFocus）：「提醒方式」一节最后一行，名字 + 副标题 + 开关
        var duringCalls = new ToggleSwitch { IsOn = draft.DuringFocus };
        var duringCallsRow = DetailRow(T("开会、通话时也照常提醒"), duringCalls, T("别的程序正在用麦克风时，这一条照样按上面的方式提醒"),
            info: T("给要紧的提醒用。关着时这一条跟着 设置 › 提醒 › 开会、通话时 那一档。"));
        var fullSeconds = new ComboBox
        {
            ItemsSource = Reminders.FullChoices.Select(seconds => seconds == 0 ? T("点了才收") : Reminders.DurationTitle(seconds)).ToList(),
            MinWidth = 160,
        };
        fullSeconds.SelectedIndex = Math.Max(0, Array.IndexOf(Reminders.FullChoices, draft.FullSeconds));
        var fullRow = DetailRow(T("多久自己收起"), fullSeconds, info: T("全屏提醒过了这么久自己收起；选「点了才收」就一直盖着，点了按钮才收。"));
        var presets = StatusScreenHost.Presets;
        var status = new ComboBox { ItemsSource = presets.Select(StatusPresets.DisplayTitle).ToList(), MinWidth = 160 };
        status.SelectedIndex = Math.Max(0, presets.FindIndex(preset => preset.Id == draft.StatusID));
        var statusRow = DetailRow(T("进入哪个状态"), status, info: T("到点直接进入这个状态，样式、自动结束照 设置 › 状态屏 里它的设置。"));
        // 试听（mac AuditionButton）：提示音真的放选的那一声，朗读标题真的念一遍（再点一下停）；「无」时停用
        var hear = SettingsUi.Audition(T("试听"), () =>
        {
            if (draft.Sound == Reminder.SoundSpeak)
            {
                _spokenPreview = Reminders.DisplayTitle(draft);
                Speech.Toggle(_spokenPreview, null);
            }
            else if (draft.Sound == Reminder.SoundChime)
            {
                ReminderSound.Play(draft.Chime, preview: true);
            }
        });
        var sound = DetailChoice(T("声音"), string.Empty, Reminders.Sounds.Select(Reminders.SoundTitle).ToArray(), Math.Max(0, Array.IndexOf(Reminders.Sounds, draft.Sound)), before: hear);
        // mac 上选的、这台没有的声音（个人「声音」文件夹里的、自己选的文件）和「自定义…」填的催促间隔：多列一项留着，
        // 不然改个标题一保存就换成了默认的、再同步回去把 mac 上选的抹掉（审查方 2026-11-05）。
        // 提示音（PLAN-v16 E2）：系统的 ｜ 自己选过的文件 ｜ 末尾「选择文件…」（不是一个声音，选了弹文件框、选中回到原来那个）。
        var chimeIds = Reminders.WindowsChimes.Select(item => item.Name).ToList();
        chimeIds.AddRange(ReminderSound.Files().Where(id => !chimeIds.Contains(id)));
        if (!chimeIds.Contains(draft.Chime))
        {
            chimeIds.Add(draft.Chime);
        }

        List<string> ChimeTitles()
            => chimeIds.Select(id => Reminders.ChimeTitle(id, ReminderSound.Exists(id))).Append(T("选择文件…")).ToList();

        var chime = new ComboBox { ItemsSource = ChimeTitles(), MinWidth = 160 };
        chime.SelectedIndex = chimeIds.IndexOf(draft.Chime);
        AutomationProperties.SetName(chime, T("提示音"));
        var chimeRow = DetailRow(T("提示音"), SettingsUi.Beside(SettingsUi.Audition(T("试听"), () => ReminderSound.Play(draft.Chime, preview: true)), chime));
        var chimeIndex = chime.SelectedIndex;
        // 选的文件存不下的原因（mac importProblem：橙字写在提示音那一行）
        string? chimeProblem = null;

        // 提示音那一行的副标题（mac chimePicker 的 label 第二行）：存不下的原因（橙字）｜ 这台没有这个声音 ｜ 自己选的文件只在这台、最多放多久
        void ChimeNote()
        {
            var id = chimeIndex >= 0 && chimeIndex < chimeIds.Count ? chimeIds[chimeIndex] : draft.Chime;
            var note = chimeProblem
                ?? (!ReminderSound.Exists(id) ? T("这台电脑上没有这个声音，到点响「{0}」", Reminders.ChimeTitle(Reminders.DefaultChime))
                    : Reminders.ChimeFileName(id) is not null ? T("自己选的文件只存在这台电脑上，最多响 {0} 秒", Reminders.MaxChimeSeconds)
                    : string.Empty);
            SettingsUi.SetDescription(chimeRow, note, chimeProblem is not null);
        }

        var quiet = false;
        chime.SelectionChanged += (_, _) =>
        {
            if (quiet || chime.SelectedIndex < 0)
            {
                return;
            }

            if (chime.SelectedIndex < chimeIds.Count)
            {
                // 选了就试听一声（mac 同样）。
                chimeIndex = chime.SelectedIndex;
                chimeProblem = null;
                ChimeNote();
                ReminderSound.Play(chimeIds[chimeIndex], preview: true);
                return;
            }

            // 「选择文件…」：先回到原来那个（取消了就是它），选好了再换
            quiet = true;
            chime.SelectedIndex = chimeIndex;
            quiet = false;
            PickChime();
        };

        async void PickChime()
        {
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

                var id = await ReminderSound.ImportAsync(file.Path);
                if (!chimeIds.Contains(id))
                {
                    chimeIds.Add(id);
                }

                quiet = true;
                chime.ItemsSource = ChimeTitles();
                chime.SelectedIndex = chimeIndex = chimeIds.IndexOf(id);
                quiet = false;
                chimeProblem = null;
                ChimeNote();
                ReminderSound.Play(id, preview: true);
            }
            catch (InvalidOperationException ex)
            {
                chimeProblem = ex.Message;
                ChimeNote();
            }
            catch (Exception ex)
            {
                Log.Error("reminder.sound-pick-failed", ex);
                chimeProblem = T("没能打开这个文件");
                ChimeNote();
            }
        }

        // 没理会时再催：菜单那几档 + 末尾「自定义…」（下面一行「每隔 [N] 分钟」，1–120；mac 同样能填，同步来的这种值落在这里）
        var nagChoices = Reminders.NagChoices.ToList();
        var nag = new ComboBox
        {
            ItemsSource = nagChoices.Select(minutes => minutes == 0 ? T("不催") : T("每 {0} 分钟", minutes)).Append(T("自定义…")).ToList(),
            MinWidth = 160,
        };
        nag.SelectedIndex = nagChoices.Contains(draft.NagMinutes) ? nagChoices.IndexOf(draft.NagMinutes) : nagChoices.Count;
        var nagRow = DetailRow(T("没理会时再催"), nag, T("没点「知道了」或「稍后」就再响一次，第 3 次换成全屏，之后不再催"),
            info: T("隔这么久再响一次；点了「知道了」或「稍后」就不再催。"));
        var nagCustom = new NumberBox
        {
            Minimum = 1,
            Maximum = Reminders.MaxNag,
            SmallChange = 1,
            LargeChange = 5,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Inline,
            // 「不催」切到「自定义…」时填 2（mac）；存着的是菜单以外的数时就是它
            Value = Reminders.IsValidNag(draft.NagMinutes) && draft.NagMinutes > 0 ? draft.NagMinutes : 2,
            MinWidth = 120,
        };
        AutomationProperties.SetName(nagCustom, T("每隔"));
        var nagCustomRow = DetailRow(T("每隔"), new StackPanel
        {
            Orientation = Orientation.Horizontal,
            Spacing = 6,
            Children = { nagCustom, new TextBlock { Text = T("分钟"), Foreground = Theme.SecondaryText(), VerticalAlignment = VerticalAlignment.Center } },
        }, T("1–120 分钟"));
        var wasCustomNag = nag.SelectedIndex >= nagChoices.Count;
        // 建页时控件里的样子（第一次 Refresh 算出来的那份）：还没存的那条只有和它不一样了才算改过、才进列表——
        // 输入框建好后会补发一次 TextChanged，那一下不算改（mac 只在真的改了时才存）
        Reminder? baseline = null;
        int CustomNag() => double.IsNaN(nagCustom.Value) ? 2 : Math.Clamp((int)Math.Round(nagCustom.Value), 1, Reminders.MaxNag);

        // 照 mac 的分组：标题、说明、图标一节（页脚是字数上限）｜ 时间 ｜ 提醒方式 ｜ 声音和催促 ｜ 删除
        AddDetailSection(null, titleRow, noteRow, iconRow, SettingsUi.Footnote(T("标题最多 {0} 个字，说明最多 {1} 个字。", Reminders.MaxTitle, Reminders.MaxDetail)));
        // 先交出标题、说明、图标，下面三节一批一批排（PLAN-v53，mac LaterSections：日期时刻选择器、大卡和图标格子挤在同一帧里要卡一下）
        Later(() => AddDetailSection(T("时间"), kindRow, monthDayRow, everyRow, daysRow, allDayRow, timeRow, untilRow, timeNote));
        var alertRows = new List<UIElement> { alert.View };
        if (statusOff is not null)
        {
            alertRows.Add(statusOff);
        }

        alertRows.AddRange(new UIElement[] { fullRow, statusRow, duringCallsRow, alertNote });
        Later(() => AddDetailSection(L10n.Id("reminders.alertSection", "提醒方式"), alertRows.ToArray()));
        Later(() =>
        {
            AddDetailSection(T("声音和催促"), sound.View, chimeRow, nagRow, nagCustomRow);
            // 还没存的没有可删的（返回就不留，mac 同）
            if (unsaved)
            {
                return;
            }

            AddDetailDelete(T("删除"), !Reminders.IsPristine(stored), T("删除「{0}」？", Reminders.DisplayTitle(stored)), T("自己加的、改过的提醒删掉就找不回来了。"), () =>
            {
                StopPreviews();
                var settings = SettingsService.Current;
                settings.Reminders = Reminders.Sanitized(Reminders.Removing(stored.Id, Reminders.Load(settings.Reminders)));
                SaveOwn();
                BuildPage("reminders");
            });
        });

        // 一次性的选到比下一个整分还早：夹回那一刻（mac DatePicker 的下限 Reminder.earliestPick，夹住时也不带秒）。只在改日期 / 时刻时夹：
        // 原来就过了点的那条照旧显示、页头橙字，改标题不会把它挪到现在（同 mac）
        void ClampOnce()
        {
            if (!ready || ReminderRepeats.All[Math.Max(0, kind.SelectedIndex)] != ReminderRepeat.Once)
            {
                return;
            }

            var now = ReminderMath.Local(DateTime.UtcNow, zone);
            var earliest = new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, 0).AddMinutes(1);
            var picked = date.Date.Date + TimeSpan.FromMinutes(Math.Floor(time.Time.TotalMinutes));
            if (picked >= earliest)
            {
                return;
            }

            ready = false;
            date.Date = new DateTimeOffset(earliest.Date);
            time.Time = earliest.TimeOfDay;
            ready = true;
        }

        // 换重复方式（mac repeating）：每天 / 工作日改勾那几天，换回每周只勾今天，换成一次而时间过了给下一个整点
        kind.SelectionChanged += (_, _) =>
        {
            if (!ready || kind.SelectedIndex < 0)
            {
                return;
            }

            var repeated = ReminderRepeats.Repeating(draft.Schedule, ReminderRepeats.All[kind.SelectedIndex], DateTime.UtcNow, zone);
            ready = false;
            foreach (var (day, toggle) in dayToggles)
            {
                toggle.IsChecked = repeated.Days.Contains(day);
            }

            if (repeated.Kind == ReminderSchedule.Once)
            {
                var local = ReminderMath.Local(ReminderTime.ToUtc(repeated.Date), zone);
                date.Date = new DateTimeOffset(local.Date);
                time.Time = local.TimeOfDay;
            }

            ready = true;
            Refresh();
        };
        allDay.Toggled += (_, _) =>
        {
            if (!ready)
            {
                return;
            }

            if (!allDay.IsOn)
            {
                ready = false;
                time.Time = TimeSpan.FromHours(9);
                until.Time = TimeSpan.FromHours(18);
                ready = true;
            }

            Refresh();
        };

        void Refresh()
        {
            if (title.Text != shownTitle)
            {
                draft.Title = shownTitle = title.Text;
            }

            if (detail.Text != shownDetail)
            {
                shownDetail = detail.Text;
                var had = draft.Detail is not null;
                draft.Detail = detail.Text.Length == 0 ? null : detail.Text;
                if (had != (draft.Detail is not null))
                {
                    // 大卡上那条提示有没有第二道字
                    redrawAlerts();
                }
            }

            var repeat = ReminderRepeats.All[Math.Max(0, kind.SelectedIndex)];
            var next = draft.Schedule.Copy();
            next.Kind = repeat switch
            {
                ReminderRepeat.Once => ReminderSchedule.Once,
                ReminderRepeat.Monthly => ReminderSchedule.Monthly,
                ReminderRepeat.Interval => ReminderSchedule.Interval,
                _ => ReminderSchedule.Weekly,
            };
            var wholeDay = next.Kind == ReminderSchedule.Interval && allDay.IsOn;
            var minutes = (int)time.Time.TotalMinutes;
            if (next.Kind == ReminderSchedule.Once)
            {
                var local = date.Date.Date + TimeSpan.FromMinutes(Math.Floor(time.Time.TotalMinutes));
                next.Date = ReminderTime.FromUtc(ReminderMath.LocalToUtc(local, zone));
            }
            else
            {
                next.Time = minutes;
            }

            next.Until = until.Time == TimeSpan.Zero ? 1440 : (int)until.Time.TotalMinutes;
            if (wholeDay)
            {
                next.Time = 0;
                next.Until = 1440;
            }

            next.Day = monthDay.SelectedIndex + 1;
            next.Every = ReminderSchedule.EveryChoices[Math.Max(0, every.SelectedIndex)];
            next.Days = repeat switch
            {
                ReminderRepeat.Daily => ReminderSchedule.AllDays.ToList(),
                ReminderRepeat.Workdays => ReminderSchedule.Workdays.ToList(),
                _ => dayToggles.Where(item => item.Button.IsChecked == true).Select(item => item.Day).Order().ToList(),
            };
            draft.Schedule = next.Sanitized();
            draft.Alert = alerts[Math.Max(0, alert.SelectedIndex)];
            draft.FullSeconds = Reminders.FullChoices[Math.Max(0, fullSeconds.SelectedIndex)];
            draft.StatusID = presets.Count > 0 ? presets[Math.Max(0, status.SelectedIndex)].Id : string.Empty;
            draft.Sound = Reminders.Sounds[Math.Max(0, sound.SelectedIndex)];
            draft.DuringFocus = duringCalls.IsOn;
            if (chime.SelectedIndex >= 0 && chime.SelectedIndex < chimeIds.Count)
            {
                draft.Chime = chimeIds[chime.SelectedIndex];
            }

            var customNag = nag.SelectedIndex >= nagChoices.Count;
            if (customNag && !wasCustomNag)
            {
                // 切到「自定义…」：接着现在的那档，「不催」时填 2（mac nagRows）；先记下再改值（改值会再进一次 Refresh）
                wasCustomNag = true;
                nagCustom.Value = draft.NagMinutes > 0 ? draft.NagMinutes : 2;
            }

            wasCustomNag = customNag;
            draft.NagMinutes = customNag ? CustomNag() : nagChoices[Math.Max(0, nag.SelectedIndex)];

            // 按种类露出要填的那几样（mac ScheduleSection 的 switch、alertSection / soundSection 的 if）
            ShowRows(ready,
                (monthDayRow, next.Kind == ReminderSchedule.Monthly),
                (everyRow, next.Kind == ReminderSchedule.Interval),
                (daysRow, repeat is ReminderRepeat.Weekly or ReminderRepeat.Interval),
                (allDayRow, next.Kind == ReminderSchedule.Interval),
                (timeRow, !wholeDay),
                (untilRow, next.Kind == ReminderSchedule.Interval && !wholeDay),
                (fullRow, draft.Alert == Reminder.Full),
                (statusRow, draft.Alert == Reminder.Status),
                (chimeRow, draft.Sound == Reminder.SoundChime),
                (nagCustomRow, customNag));
            date.Visibility = next.Kind == ReminderSchedule.Once ? Visibility.Visible : Visibility.Collapsed;
            var timeTitle = next.Kind == ReminderSchedule.Interval ? T("从") : next.Kind == ReminderSchedule.Once ? T("日期和时间") : T("时间");
            SetRowTitle(timeRow, timeTitle);
            AutomationProperties.SetName(time, timeTitle);
            SettingsUi.SetDescription(untilRow, until.Time != TimeSpan.Zero && until.Time < time.Time ? T("第二天") : string.Empty);
            timeNote.Text = ReminderRepeats.Footnote(next.Kind);
            hear.IsEnabled = draft.Sound != Reminder.SoundNone;
            // 提醒方式那一节的页脚（mac alertSection footer；Windows 录屏录音时降成一条提示、也不出声，进不去状态屏时退成全屏）
            alertNote.Text = draft.Alert == Reminder.Status
                ? T("状态屏会拦住键盘鼠标，按住 Esc 或者到了状态的自动结束时间才退出。进不去时改成全屏提醒；正在录屏、录音时改成一条提示、也不出声。")
                : T("正在录屏、录音时，边框和全屏改成一条提示、也不出声，免得录进去。");
            ChimeNote();

            // 改了就存（E1）：标题空着时页头橙字，存的标题留原来的
            var named = StatusPresets.OneLine(draft.Title).Length > 0;
            var saving = draft.Copy();
            if (named)
            {
                lastTitle = StatusPresets.OneLine(draft.Title);
            }
            else
            {
                saving.Title = lastTitle;
            }

            var problem = named ? Reminders.Problem(saving, DateTime.UtcNow) : T("标题空着：先留着原来的「{0}」", Reminders.DisplayTitle(saving));
            var statusTitle = saving.Alert == Reminder.Status ? presets.FirstOrDefault(preset => preset.Id == saving.StatusID) is { } chosen ? StatusPresets.DisplayTitle(chosen) : null : null;
            rename(Reminders.DisplayTitle(saving));
            hint.Text = problem ?? Reminders.Summary(saving, DateTime.UtcNow, zone, statusTitle);
            hint.Foreground = problem is null ? Theme.SecondaryText() : Theme.Caution();
            if (addButton is not null)
            {
                addButton.IsEnabled = problem is null && Reminders.Load(SettingsService.Current.Reminders).Count < Reminders.MaxCount;
            }

            if (!ready)
            {
                baseline ??= saving.Copy();
                return;
            }

            var edited = baseline is null || !saving.SameAs(baseline);
            SaveDetailSoon(() =>
            {
                var settings = SettingsService.Current;
                var list = Reminders.Load(settings.Reminders);
                if (list.Any(item => item.Id == saving.Id))
                {
                    settings.Reminders = Reminders.Sanitized(Reminders.Updating(list, saving));
                }
                else if (edited && _pendingReminder?.Id == saving.Id && list.Count < Reminders.MaxCount)
                {
                    // 还没存的那条第一次改动：加到末尾（mac Reminder.saving），之后就是存好的一条；「添加」不再要了
                    settings.Reminders = Reminders.Sanitized(Reminders.Adding(saving, list));
                    _pendingReminder = null;
                    if (addButton is not null)
                    {
                        addButton.Visibility = Visibility.Collapsed;
                    }
                }
                else
                {
                    return;
                }

                _shownReminders = settings.Reminders;
                SaveOwn();
            });
        }

        title.TextChanged += (_, _) => Refresh();
        detail.TextChanged += (_, _) => Refresh();
        foreach (var box in new[] { kind, monthDay, every, fullSeconds, status, chime, nag })
        {
            box.SelectionChanged += (_, _) => Refresh();
        }

        alert.SelectionChanged += (_, _) => Refresh();
        sound.SelectionChanged += (_, _) => Refresh();
        duringCalls.Toggled += (_, _) => Refresh();

        date.DateChanged += (_, _) =>
        {
            ClampOnce();
            Refresh();
        };
        nagCustom.ValueChanged += (_, _) => Refresh();
        time.TimeChanged += (_, _) =>
        {
            ClampOnce();
            Refresh();
        };
        until.TimeChanged += (_, _) => Refresh();
        foreach (var (_, toggle) in dayToggles)
        {
            toggle.Click += (_, _) => Refresh();
        }

        changed = Refresh;
        SelectIcon(draft.Symbol);
        ready = true;
    }

    /// <summary>
    /// 「添加」（mac 页头的「添加」：save + dismiss）：改过的先写掉（第一次改动已经进了列表），没改过的这时加进列表，回列表；
    /// 满了（这期间别处加满的）响一声不加。
    /// </summary>
    private void AddPendingReminder()
    {
        StopPreviews();
        FlushDetail();
        if (_pendingReminder is { } adding)
        {
            var settings = SettingsService.Current;
            var list = Reminders.Load(settings.Reminders);
            if (list.Count >= Reminders.MaxCount)
            {
                SystemSound.Beep();
                return;
            }

            if (list.All(item => item.Id != adding.Id))
            {
                settings.Reminders = Reminders.Sanitized(Reminders.Adding(adding, list));
                _shownReminders = settings.Reminders;
                SaveOwn();
            }
        }

        _pendingReminder = null;
        _detail = null;
        BuildPage("reminders");
    }
}
