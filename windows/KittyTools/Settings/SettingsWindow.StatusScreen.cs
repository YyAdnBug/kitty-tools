// 设置 › 状态屏（PLAN-v12 N5，照 mac Settings/StatusScreenTab.swift + StatusPresetDetail.swift）：状态列表
// （每行 = 表情的静止画面 + 标题 + 一行摘要；点一行编辑，右键 编辑… / 上移 / 下移 / 删除，组标题右边「＋」新状态 / 恢复自带的状态）｜
// 进入（按快捷键直接进入排在最前面的状态）｜ 动画（告示上的动画、自动下载动画表情）｜ 退出（怎么退出 + 速查表、退出提示的开关、退出密码）｜ 关于这个插件
// （PLAN-v44 复查起状态屏是插件，照 mac：从 设置 › 插件 推进来、页头没有总开关）。
// 编辑是详情页：标题、说明、图标格子（无 + 28 个表情 + 动画表情 + 系统表情）、样式（整行四张大卡）+ 缩小的预览、电源（三张小缩略图）、自动结束。
// 页里不放「进入」「试一下」这类会真的进入状态屏的按钮（mac 同样）。
using KittyTools.Core;
using KittyTools.Infrastructure;
using KittyTools.Ui;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Controls.Primitives;
using Microsoft.UI.Xaml.Media;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    private void BuildStatusScreen()
    {
        SetPluginBack();
        AddHeader(PageHeader("statusScreen", T("拦住键盘鼠标的全屏告示")));
        var settings = SettingsService.Current;
        var presets = StatusScreenHost.Presets;
        _shownStatuses = settings.StatusScreenPresets;
        // 详情页（PLAN-v23 E1）：那一条还在就推进它，不在了回列表
        if (_detail is { Page: "statusScreen" } open)
        {
            if (presets.FirstOrDefault(item => item.Id == open.Id) is { } shown)
            {
                ClearPage();
                BuildStatusPresetDetail(shown, presets.Count > 1);
                return;
            }

            _detail = null;
        }

        void Persist(List<StatusPreset> next)
        {
            // 页面开着时同步换了列表（PLAN-v12 第 7 批，同网页搜索 E19）：别拿建页时那份把别的电脑刚改的盖掉。
            if (!ReferenceEquals(settings.StatusScreenPresets, _shownStatuses))
            {
                NoticeHost.Show(T("状态刚从别的电脑同步过来"), T("这一页换成了最新的，再改一次"), NoticeTone.Warning);
                BuildPage("statusScreen");
                return;
            }

            settings.StatusScreenPresets = StatusPresets.Sanitized(next);
            SettingsService.Save();
            BuildPage("statusScreen");
        }

        // 状态。「+」在组标题右边（PLAN-v53，mac 拍板 5）；点一行就推进去，没有「−」：删除在详情页、右键、键盘 Delete
        var isFull = presets.Count >= StatusPresets.MaxCount;
        var add = new Button { IsEnabled = !isFull };
        AutomationProperties.SetName(add, T("添加状态"));
        ToolTipService.SetToolTip(add, isFull ? T("最多 {0} 个状态", StatusPresets.MaxCount) : T("添加状态"));
        var addMenu = new MenuFlyout { Placement = FlyoutPlacementMode.BottomEdgeAlignedRight };
        var newItem = new MenuFlyoutItem { Text = T("新状态") };
        newItem.Click += (_, _) =>
        {
            // 新建 = 先加进列表、再推进它的详情（同 mac）
            var draft = StatusPresets.New();
            _detail = ("statusScreen", draft.Id);
            Persist(StatusPresets.Adding(draft, presets));
        };
        var restore = new MenuFlyoutItem { Text = T("恢复自带的状态"), IsEnabled = StatusPresets.MissingBuiltIns(presets).Count > 0 };
        restore.Click += (_, _) => Persist(StatusPresets.RestoringBuiltIns(presets));
        addMenu.Items.Add(newItem);
        addMenu.Items.Add(new MenuFlyoutSeparator());
        addMenu.Items.Add(restore);
        add.Flyout = addMenu;
        _content.Children.Add(Anchor("statusScreen.list", (FrameworkElement)SettingsUi.Section(T("状态"), null,
            settings.StatusScreenHotKeyEntersFirst
                ? T("拖动调整顺序，点一行编辑。排在最前面的状态就是全局快捷键进入的那个。至少留一个；删掉的自带状态可以从「+」里恢复。")
                : T("拖动调整顺序，点一行编辑。按全局快捷键选状态时，卡片也按这个顺序排。至少留一个；删掉的自带状态可以从「+」里恢复。"),
            ListEditBar(T("状态（拖动排序）"), add))));
        // 拖动排序、键盘 Enter / Delete / Alt + ↑↓（PLAN-v23 L1，mac StatusScreenTab 的 List .onMove / onDeleteCommand）
        var presetRows = presets.Select((_, index) => StatusPresetRow(presets, index, Persist)).ToList();
        _content.Children.Add(ReorderableList(presetRows, T("状态（拖动排序）"), order => Persist(order.Select(index => presets[index]).ToList())));

        // 页脚只留状态那句（PLAN-v28 X6：满了）
        if (isFull)
        {
            _content.Children.Add(SettingsUi.Footnote(T("最多 {0} 个，已经满了，删掉一个才能再加。", StatusPresets.MaxCount)));
        }

        // 进入
        // 说明在组标题的 ⓘ 里（mac InfoHeader「进入」）
        _content.Children.Add(SettingsUi.Section(T("进入"), null,
            T("快捷键在 设置 › 快捷键 里设置，默认没有。在托盘、主界面、启动器里选一个状态，都是直接进入。")));
        Anchor("statusScreen.entersFirst", AddToggle(T("按快捷键直接进入排在最前面的状态"), T("关着时，按快捷键先出一排预览卡片，选一个再进"),
            settings.StatusScreenHotKeyEntersFirst,
            isOn =>
            {
                settings.StatusScreenHotKeyEntersFirst = isOn;
                SettingsService.Save();
            }));

        // 动画
        _content.Children.Add(SettingsUi.Section(T("动画")));
        // 删掉了的选项（PLAN-v53）：改过才列
        RetiredRow("statusScreen.animations", () => AddToggle(T("告示上的动画"), T("关掉后表情不动、不做出场"),
            settings.StatusScreenAnimations,
            isOn =>
            {
                settings.StatusScreenAnimations = isOn;
                SettingsService.Save();
            }, T("屏幕边上也不冒眼睛；标题照样晃一下。系统设置里关了「动画效果」时，这些动画都不做，标题也不晃。")));
        AddEmojiPackToggle();

        // 退出
        // 「退出」是退出状态屏（不是退出程序，mac statusScreen.exitSection）；安全那段在组标题的 ⓘ 里，页脚只留后果那句
        _content.Children.Add(SettingsUi.Section(L10n.Id("statusScreen.exitSection", "退出"), null,
            T("没设退出密码时照着提示谁都能退出，设了也拦不住 Ctrl+Alt+Del、电源键和合盖。要防别人动电脑，进入之后再锁定屏幕（Win+L）：电脑照样不睡，回来解锁就结束——忘了退出密码也这样出来。")));
        Anchor("statusScreen.exit", AddShortcutsRow("statusScreen", T("怎么退出"),
            T("按住 Esc 两秒；或者动一下鼠标，再用鼠标按住屏幕底部出现的提示两秒（不遮屏的按住顶上的胶囊，或点托盘图标）。到了自动结束的时间、解锁电脑回来时，也会结束。")));
        RetiredRow("statusScreen.exitHint", () => AddToggle(T("有人碰键盘或鼠标时显示怎么退出"), T("关掉后屏幕上不再提示，只能按住 Esc 两秒退出；键盘上没有 Esc 键的别关"),
            settings.StatusScreenExitHint,
            isOn =>
            {
                settings.StatusScreenExitHint = isOn;
                SettingsService.Save();
            }));
        _content.Children.Add(PasscodeRow());
        _content.Children.Add(SettingsUi.Footnote(T("状态屏是告示加防误触，不是安全措施。")));
        AddPluginAbout(Feature.StatusScreen);
    }

    /// <summary>一行状态（mac StatusPresetRow）：表情的静止画面（没选的是家族色块）+ 标题 + 摘要；点一下编辑，右键 编辑… / 上移 / 下移 / 删除。</summary>
    private Border StatusPresetRow(List<StatusPreset> presets, int index, Action<List<StatusPreset>> persist)
    {
        var preset = presets[index];
        var dark = _content.ActualTheme == ElementTheme.Dark || Theme.EffectiveTheme == ElementTheme.Dark;
        FrameworkElement leading = preset.Symbol.Length > 0
            ? StatusEmoji.Still(preset.Symbol, 24, dark)
            : KindTile.Create("statusScreen", "\uE8E4", 24);

        void EditAsync() => OpenDetail("statusScreen", preset.Id);

        async Task RemoveAsync()
        {
            if (presets.Count <= 1)
            {
                return;
            }

            // 和自带的一模一样的直接删（「＋」里能原样加回来），自己加的、改过的先确认。
            if (!StatusPresets.IsPristine(preset))
            {
                var dialog = new ContentDialog
                {
                    RequestedTheme = Theme.ElementTheme,
                    Title = T("删除「{0}」？", StatusPresets.DisplayTitle(preset)),
                    Content = T("自己加的、改过的状态删掉就找不回来了。"),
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

            persist(StatusPresets.Removing(preset.Id, presets));
        }

        var card = SettingsUi.Card(StatusPresets.DisplayTitle(preset), StatusPresets.Summary(preset), null, EditAsync, leading: leading);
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
        Add(T("上移"), index > 0, () => persist(StatusPresets.Moving(preset.Id, -1, presets)));
        Add(T("下移"), index < presets.Count - 1, () => persist(StatusPresets.Moving(preset.Id, 1, presets)));
        menu.Items.Add(new MenuFlyoutSeparator());
        Add(StatusPresets.IsPristine(preset) ? T("删除") : T("删除…"), presets.Count > 1, () => _ = RemoveAsync());
        card.ContextFlyout = menu;
        return card;
    }

    /// <summary>
    /// 一个状态的详情页（PLAN-v23 E1，mac StatusPresetDetail 的分组表单，组都不带名字）：标题、说明、图标（中间大预览一直播动画，REVIEW G9）｜
    /// 样式（整行四张大卡）+ 会动的缩小预览 ｜ 电源（三张小缩略图）、自动结束 ｜ 删除（只剩一个时灰着、下面「至少留一个状态。」）。改了就存；标题空着时页头橙字、存的标题留原来的。
    /// </summary>
    private void BuildStatusPresetDetail(StatusPreset stored, bool canDelete)
    {
        var draft = stored.Copy();
        var ready = false;
        // 标题空着时存的是最后一次有字的标题（mac 每改一下就存，留下的就是它）
        var lastTitle = stored.Title;
        var dark = Theme.EffectiveTheme == ElementTheme.Dark;
        var headerIcon = new ContentControl { Width = 40, Height = 40, VerticalAlignment = VerticalAlignment.Center };
        var (rename, hint) = AddDetailHeader(T("状态屏"), StatusPresets.DisplayTitle(stored), headerIcon);
        // 没改过的自带状态显示翻好的（英文界面里「马上回来」是 Be Right Back），不动它就照存的中文留着（同 mac：只翻显示）
        var shownTitle = StatusPresets.DisplayTitle(draft);
        var shownDetail = StatusPresets.DisplayDetail(draft) ?? string.Empty;
        var title = new TextBox { Text = shownTitle, PlaceholderText = T("如 马上回来"), MaxLength = StatusPresets.MaxTitle };
        var detail = new TextBox { Text = shownDetail, PlaceholderText = T("可不填"), MaxLength = StatusPresets.MaxDetail };
        var titleRow = DetailRow(T("标题"), title, info: T("告示正中的大字，托盘、启动器里列的也是它。"));
        var noteRow = DetailRow(T("说明"), detail, info: T("写在标题下面一行，字小一点。"));
        var previewHost = new Border { HorizontalAlignment = HorizontalAlignment.Center };
        // 样式是整行铺开的四张大卡（PLAN-v53，mac .largeCards：这一页最要紧的样子），电源三张小缩略图，自动结束同 mac 的横排单选；名字下面那句随选项换
        var styles = DetailCards(T("样式"), index => StyleNote(StatusPresets.Styles[index]), StatusPresets.Styles.Select(StatusPresets.StyleTitle).ToArray(),
            (index, width) => Thumbnails.StatusLook(StatusPresets.Styles[index], draft.Symbol, width), Array.IndexOf(StatusPresets.Styles, draft.Style), out var redrawStyles);
        string StyleNote(string style)
        {
            var look = draft.Copy();
            look.Style = style;
            return StatusPresets.StyleExplanation(look);
        }

        // PLAN-v29 Z1 Z2（mac StatusPresetDetail）：「鼠标和触控板也拦」只在不遮屏时出现，「显示时间」只在告示、透出时出现
        var blocksPointer = new ToggleSwitch { IsOn = draft.BlocksPointer };
        var blocksRow = DetailRow(T("鼠标和触控板也拦"), blocksPointer, info: T("键盘一直拦着。关掉时鼠标照常能点，用它按住顶上的胶囊两秒就退出。"));
        var showsTime = new ToggleSwitch { IsOn = draft.ShowsTime };
        var showsTimeRow = DetailRow(T("显示时间"), showsTime, T("几点开始、过了多久；定了自动结束的是还剩多久"), T("不想让人看出离开了多久，就关掉。"));
        var powers = DetailThumbnails(T("电源"), index => PowerNote(StatusPresets.Powers[index]), StatusPresets.Powers.Select(StatusPresets.PowerTitle).ToArray(),
            index => Thumbnails.StatusPower(StatusPresets.Powers[index]), Array.IndexOf(StatusPresets.Powers, draft.Power));
        static string PowerNote(string power) => power switch
        {
            StatusPresets.Normal => T("闲着时照常熄屏、睡眠"),
            StatusPresets.DisplayOn => T("屏幕一直亮着"),
            _ => T("屏幕可以熄，电脑不睡眠"),
        };
        var ends = DetailChoice(T("自动结束"), string.Empty, StatusPresets.AutoEndChoices.Select(StatusPresets.AutoEndTitle).ToArray(),
            Math.Max(0, Array.IndexOf(StatusPresets.AutoEndChoices, draft.AutoEndMinutes)), radios: true, info: T("过了这么久自己退出状态屏，不用按住 Esc。"));

        // 图标格子：第一格「无」，后面 28 个表情的静止画面，再是「动画表情」「系统表情」，选中的外面一圈强调色；左边大预览一直播动画（G9）。
        var icons = new VariableSizedWrapGrid { Orientation = Orientation.Horizontal, MaximumRowsOrColumns = 7, ItemWidth = 44, ItemHeight = 44 };
        var (iconRow, showPreview) = IconPicker(icons);
        var iconButtons = new List<(string Id, Button Button)>();
        // 「动画表情」「系统表情」两格画的是选着的那个：选中一变就重画（R107 审查）
        var cellRefreshers = new List<Action>();
        void SelectIcon(string id)
        {
            draft.Symbol = id;
            headerIcon.Content = id.Length > 0 ? StatusEmoji.Still(id, 40, dark) : KindTile.Create("statusScreen", "\uE8E4", 40);
            showPreview(id);
            redrawStyles();
            foreach (var refresh in cellRefreshers)
            {
                refresh();
            }

            foreach (var (value, button) in iconButtons)
            {
                button.BorderBrush = EmojiChoice.Selected(value, id) ? new SolidColorBrush(Theme.AccentColor) : new SolidColorBrush(Colors.Transparent);
            }

            Refresh();
        }

        // 按钮的 lambda 调 SelectIcon → Refresh，Refresh 用到的控件都在上面建好了（不然编译器判 CS0165）。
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

        // 照 mac 的分组（PLAN-v44 复查截图 9）：都没有组名——标题、说明、图标 ｜ 样式、两个开关、预览 ｜ 电源、自动结束 ｜ 删除
        AddDetailSection(null, titleRow, noteRow, iconRow, SettingsUi.Footnote(T("标题最多 {0} 个字，说明最多 {1} 个字。", StatusPresets.MaxTitle, StatusPresets.MaxDetail)));
        AddDetailSection(null, styles.View, blocksRow, showsTimeRow, SettingsUi.Row(previewHost));
        AddDetailSection(null, powers.View, ends.View,
            SettingsUi.Footnote(T("电源只管闲置的时候：屏幕锁定后照常熄灭，合上盖子照样睡眠。屏幕常亮时电脑也不睡眠。")));
        // 只剩一个时删除照样画、灰着，下面说为什么（mac .disabled(isOnly) + 页脚）
        AddDetailDelete(T("删除"), !StatusPresets.IsPristine(stored), T("删除「{0}」？", StatusPresets.DisplayTitle(stored)), T("自己加的、改过的状态删掉就找不回来了。"), () =>
        {
            var settings = SettingsService.Current;
            settings.StatusScreenPresets = StatusPresets.Sanitized(StatusPresets.Removing(stored.Id, StatusScreenHost.Presets));
            SaveOwn();
            BuildPage("statusScreen");
        }, enabled: canDelete, footnote: canDelete ? null : T("至少留一个状态。"));

        void Refresh()
        {
            if (title.Text != shownTitle)
            {
                draft.Title = shownTitle = title.Text;
            }

            if (detail.Text != shownDetail)
            {
                shownDetail = detail.Text;
                draft.Detail = detail.Text.Length == 0 ? null : detail.Text;
            }

            draft.Style = StatusPresets.Styles[Math.Max(0, styles.SelectedIndex)];
            draft.Power = StatusPresets.Powers[Math.Max(0, powers.SelectedIndex)];
            draft.AutoEndMinutes = StatusPresets.AutoEndChoices[Math.Max(0, ends.SelectedIndex)];
            if (draft.BlocksPointer != blocksPointer.IsOn)
            {
                // 「不遮屏」那句说明跟着换（拦不拦鼠标两种说法）
                draft.BlocksPointer = blocksPointer.IsOn;
                redrawStyles();
            }

            draft.ShowsTime = showsTime.IsOn;
            ShowRows(ready, (blocksRow, draft.Style == StatusPresets.Clear), (showsTimeRow, StatusPresets.HasClock(draft.Style)));
            // 预览里表情也动（G9；减弱动态效果时静止）
            previewHost.Child = StatusScreenView.Preview(draft, 288, 180, animated: !Motion.Reduced);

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

            var problem = named ? StatusPresets.Problem(saving) : T("标题空着：先留着原来的「{0}」", StatusPresets.DisplayTitle(saving));
            rename(StatusPresets.DisplayTitle(saving));
            hint.Text = problem ?? StatusPresets.Summary(saving);
            hint.Foreground = problem is null ? Theme.SecondaryText() : Theme.Caution();
            if (!ready)
            {
                return;
            }

            SaveDetailSoon(() =>
            {
                var settings = SettingsService.Current;
                var list = StatusScreenHost.Presets;
                if (list.All(item => item.Id != saving.Id))
                {
                    return;
                }

                settings.StatusScreenPresets = StatusPresets.Sanitized(StatusPresets.Updating(list, saving));
                _shownStatuses = settings.StatusScreenPresets;
                SaveOwn();
            });
        }

        title.TextChanged += (_, _) => Refresh();
        detail.TextChanged += (_, _) => Refresh();
        styles.SelectionChanged += (_, _) => Refresh();
        powers.SelectionChanged += (_, _) => Refresh();
        ends.SelectionChanged += (_, _) => Refresh();
        blocksPointer.Toggled += (_, _) => Refresh();
        showsTime.Toggled += (_, _) => Refresh();
        SelectIcon(draft.Symbol);
        ready = true;
    }

    /// <summary>
    /// 退出密码一行（mac passcodeRow）：没设时一个密码框（4–8 位数字），开始填了再出「再输一次」和「设置」；设了之后只写「已设置」、
    /// 右边一个「移除」（要换就移除了重设）。改它不用先输旧密码：能打开设置的人本来就在用这台电脑。存在凭据管理器里。
    /// </summary>
    private Border PasscodeRow()
    {
        var isSet = StatusScreenHost.LoadPasscode() is not null;
        if (isSet)
        {
            var remove = new Button { Content = T("移除") };
            remove.Click += (_, _) =>
            {
                StatusScreenHost.SavePasscode(null);
                BuildPage("statusScreen");
            };
            return SettingsUi.Card(T("退出密码"), T("已设置。按住满两秒之后，还要输入它才能退出。"), remove);
        }

        var first = new PasswordBox { PlaceholderText = T("4–8 位数字"), Width = 120, MaxLength = Passcode.MaxLength };
        var second = new PasswordBox { PlaceholderText = T("再输一次"), Width = 120, MaxLength = Passcode.MaxLength, Visibility = Visibility.Collapsed };
        AutomationProperties.SetName(first, T("退出密码"));
        AutomationProperties.SetName(second, T("再输一次退出密码"));
        // 「设置」是动词（设好这个密码），英文 Set，不是页名 Settings（mac 显式键 statusScreen.setPasscode）
        var set = new Button { Content = L10n.Id("statusScreen.setPasscode", "设置"), IsEnabled = false, Visibility = Visibility.Collapsed };
        var controls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        controls.Children.Add(first);
        controls.Children.Add(second);
        controls.Children.Add(set);
        var card = SettingsUi.Card(T("退出密码"), T("设了之后，按住满两秒还要输入这个密码才能退出"), controls);

        void Refresh()
        {
            var typing = first.Password.Length > 0;
            second.Visibility = set.Visibility = typing ? Visibility.Visible : Visibility.Collapsed;
            var problem = Passcode.Problem(first.Password, second.Password);
            set.IsEnabled = problem is null;
            SettingsUi.SetDescription(
                card,
                !typing ? T("设了之后，按住满两秒还要输入这个密码才能退出") : problem ?? T("两遍一样，可以设置了"),
                typing && problem is not null);
        }

        void Save()
        {
            if (Passcode.Problem(first.Password, second.Password) is not null)
            {
                return;
            }

            StatusScreenHost.SavePasscode(first.Password);
            BuildPage("statusScreen");
        }

        first.PasswordChanged += (_, _) => Refresh();
        second.PasswordChanged += (_, _) => Refresh();
        second.KeyDown += (_, args) =>
        {
            if (args.Key == Windows.System.VirtualKey.Enter)
            {
                Save();
            }
        };
        set.Click += (_, _) => Save();
        return card;
    }
}
