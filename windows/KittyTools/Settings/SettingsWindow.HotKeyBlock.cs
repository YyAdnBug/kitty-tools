// 设置 › 快捷键 最下面「在这些应用里停用」（PLAN-v17 H5 H7，mac Settings/HotKeyBlockSection.swift）：照 mac 的名单（同剪贴板「不记录」那张，
// AppListRow）——连成一个框的列表，一行图标 + 名字 + 右边「停哪些」的下拉，点一行选中，组标题右边「+ −」（「+」是正在运行的程序 + 浏览 exe），
// 「−」或 Delete 移除。下拉是「全部快捷键」或勾几个全局动作（分组同快捷键页、只列开着的功能的）。
// 「全屏游戏时停用快捷键」（Windows 独有）是快捷键页上单独一组，见 BuildHotKeys。名单存法和规则在 Core HotKeyBlock，改了保存后 ShellRuntime 当场重算。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    private void BuildHotKeyBlocks()
    {
        var settings = SettingsService.Current;
        var known = SettingsDefaults.DefaultHotKeys.Select(definition => definition.Action).ToList();
        var sections = VisibleHotKeySections().ToList();
        var shown = sections.SelectMany(section => section.Actions).ToList();
        var running = RunningApps();
        var listName = T("在这些应用里停用");
        var stored = settings.HotKeyBlockedApps;
        _page.ListReplaced = () => !ReferenceEquals(settings.HotKeyBlockedApps, stored);
        var blocks = HotKeyBlock.List(stored);
        var has = blocks.Select(block => block.Exe).ToHashSet(StringComparer.OrdinalIgnoreCase);
        _content.Children.Add(Anchor("hotkeys.blocked", (FrameworkElement)SettingsUi.Section(listName, null, null,
            ListEditBar(listName, AddAppButton(running, has, Add, T("停用快捷键")), T("移除所选的程序")))));

        void Store(Func<List<HotKeyBlock>, List<HotKeyBlock>> edit)
        {
            // 从设置现读再改（托盘那一项可能刚改过）
            settings.HotKeyBlockedApps = edit(HotKeyBlock.List(settings.HotKeyBlockedApps)).Select(block => block.Entry).ToList();
            SettingsService.Save();
            BuildPage("hotkeys");
        }

        var rows = new List<Border>();
        foreach (var block in blocks)
        {
            var exe = block.Exe;
            // 右边「停哪些」（mac 无边框的弹出菜单、次要字色）
            var scope = new DropDownButton { Content = HotKeyBlock.Scope(block), Foreground = Theme.SecondaryText() };
            SettingsUi.Plain(scope);
            var menu = new MenuFlyout { Placement = Microsoft.UI.Xaml.Controls.Primitives.FlyoutPlacementMode.BottomEdgeAlignedRight };
            var all = new ToggleMenuFlyoutItem { Text = T("全部快捷键"), IsChecked = block.Actions is null };
            all.Click += (_, _) => Store(current => current.Select(item =>
                string.Equals(item.Exe, exe, StringComparison.OrdinalIgnoreCase) ? item with { Actions = null } : item).ToList());
            menu.Items.Add(all);
            foreach (var (section, actions, _) in sections)
            {
                menu.Items.Add(new MenuFlyoutSeparator());
                menu.Items.Add(new MenuFlyoutItem { Text = section, IsEnabled = false });
                foreach (var action in actions)
                {
                    // 勾 = 这个动作停着（「全部」时每项都勾着，点一项就是从全部里去掉它；mac Toggle(isOn: block.blocks(action))）
                    var item = new ToggleMenuFlyoutItem { Text = SettingsDefaults.RowTitleShown(action), IsChecked = block.Blocks(action) };
                    var chosen = action;
                    item.Click += (_, _) => Store(current => current.Select(entry =>
                            string.Equals(entry.Exe, exe, StringComparison.OrdinalIgnoreCase)
                                ? entry.Setting(chosen, blocked: !entry.Blocks(chosen), shown, known)
                                : entry)
                        .ToList());
                    menu.Items.Add(item);
                }
            }

            scope.Flyout = menu;
            var (row, title) = AppListRow(exe, running, scope);
            Microsoft.UI.Xaml.Automation.AutomationProperties.SetName(scope, T("「{0}」里停用哪些快捷键", title));
            // 「−」和 Delete 走这一项（ListEditBar / ListKey 认「删除」）
            SettingsUi.RememberAction(row, T("删除"), true, () => Store(current =>
                current.Where(item => !string.Equals(item.Exe, exe, StringComparison.OrdinalIgnoreCase)).ToList()));
            rows.Add(row);
        }

        // 空着时框里一行次要字（mac 列表里的那一行）
        _content.Children.Add(rows.Count == 0
            ? (UIElement)SettingsUi.Row(new TextBlock { Text = T("没有停用快捷键的应用"), Foreground = Theme.SecondaryText() }, vertical: 8)
            : ReorderableList(rows, listName, null));

        void Add(string exePath)
        {
            var name = Path.GetFileName(exePath);
            if (HotKeyBlock.Parse(name) is null)
            {
                return;
            }

            Store(current =>
            {
                if (!current.Any(item => string.Equals(item.Exe, name, StringComparison.OrdinalIgnoreCase)))
                {
                    current.Add(new HotKeyBlock(name));
                }

                return current;
            });
        }

        _content.Children.Add(SettingsUi.Footnote(
            T("名单里的应用在前台时，上面的快捷键不响应，按键交给那个应用；鼠标按键看指针下面那扇窗口是不是它。也可以在那个应用里打开托盘菜单，从菜单里停用。")));
    }
}
