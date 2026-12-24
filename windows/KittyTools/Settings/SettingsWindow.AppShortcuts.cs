// 设置 › App 快捷键（插件，PLAN-v32；照 mac Settings/AppShortcutsTab.swift，88231297）：页头一句「按住一个键，看当前程序的全部快捷键」。
// 「App 快捷键」一组——按住一个键叫出来（开关）、按哪个键（Ctrl / Alt / Shift / Win，默认 Ctrl；mac 是 ⌘ ⌥ ⌃ ⇧）、按住多久
// （下拉：0.6 / 1 / 2 秒），组的 ⓘ 说怎么用、只列菜单里的；后两行在开关关着时变灰。Windows 不用另外授权，没有 mac 的「权限」组。
// 最底下一组「关于这个插件」（同保持唤醒）。行为在 AppShortcuts/。
using KittyTools.Core;
using KittyTools.Infrastructure;
using Microsoft.UI.Xaml.Controls;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    private void BuildAppShortcuts()
    {
        SetPluginBack();
        AddHeader(PageHeader("appShortcuts"));
        var settings = SettingsService.Current;
        _content.Children.Add(SettingsUi.Section(T("App 快捷键"), null,
            T("弹出前台程序菜单里的全部快捷键，按菜单分组。按着那个键再按别的键，这一下照常给程序、面板收起；松开就收起。读得到经典菜单栏、大部分 WinForms 和 Qt 程序的菜单，还有窗口里写着快捷键的按钮；资源管理器、记事本、画图和常见的浏览器列的是它们常用的快捷键。网页、编辑器里自己定义的看不到。")));

        Border? keyCard = null;
        Border? delayCard = null;
        var holdCard = Anchor("appShortcuts.hold", AddToggle(T("按住一个键叫出来"), T("只按着这一个键、不按别的键；按着时按了别的键、点了鼠标就不弹"),
            settings.AppShortcutsHold, isOn =>
            {
                settings.AppShortcutsHold = isOn;
                SettingsService.Save();
                foreach (var card in new[] { keyCard, delayCard })
                {
                    if (card is not null)
                    {
                        SetCardEnabled(card, isOn);
                    }
                }
            }));
        // 读屏提示：怎么叫出来（mac 502df540 accessibilityHint）
        SettingsUi.Hint(holdCard, T("按住选的那个键不放，等一会儿弹出前台程序的全部快捷键，松手收起"));

        var keys = HoldKeys.All.ToArray();
        var current = HoldKeys.Parse(settings.AppShortcutsHoldKey);
        // 导入的文件写了别的值时显示成 Ctrl（同读的地方）
        keyCard = Anchor("appShortcuts.key", AddCombo(T("按哪个键"), KeyNote(current), keys.Select(key => HoldKeys.Name(key)).ToArray(),
            Array.IndexOf(keys, current), index =>
            {
                settings.AppShortcutsHoldKey = HoldKeys.Key(keys[index]);
                SettingsService.Save();
                if (keyCard is not null)
                {
                    SettingsUi.SetDescription(keyCard, KeyNote(keys[index]));
                }
            }));

        var delays = HoldKeys.DelayChoices.ToArray();
        // 导入的文件写了别的数时显示成 1 秒（同读的地方）；下拉（mac Picker，不是分段）
        delayCard = Anchor("appShortcuts.delay", AddCombo(T("按住多久"), string.Empty, delays.Select(delay => DelayTitle(delay)).ToArray(),
            Array.IndexOf(delays, HoldKeys.Delay(settings.AppShortcutsDelay)), index =>
            {
                settings.AppShortcutsDelay = delays[index];
                SettingsService.Save();
            }));
        SetCardEnabled(keyCard, settings.AppShortcutsHold);
        SetCardEnabled(delayCard, settings.AppShortcutsHold);

        AddPluginAbout(Feature.AppShortcuts);
    }

    /// <summary>「按哪个键」那一行的说明：Alt、Win、Shift 按得不够久松开时照常是单按了一下（mac 只给 ⇧ 写了一句）。</summary>
    private static string KeyNote(HoldKey key) => key switch
    {
        HoldKey.Alt => T("按得不够久就松开，程序会照常选中菜单栏"),
        HoldKey.Win => T("按得不够久就松开，会照常打开开始菜单"),
        HoldKey.Shift => T("按得不够久就松开，中文输入法会照常切中英文"),
        _ => string.Empty,
    };

    /// <summary>「0.6 秒」「1 秒」「2 秒」。</summary>
    private static string DelayTitle(int milliseconds)
        => milliseconds % 1000 == 0 ? T("{0} 秒", milliseconds / 1000) : T("{0:0.#} 秒", milliseconds / 1000.0);
}
