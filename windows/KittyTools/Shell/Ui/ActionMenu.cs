// 右键菜单（PLAN-v7 §2.2）：一份条目 → 系统的 MenuFlyout。图标、键位给空的就不画——照 mac，右键菜单都不给（PLAN-v54）；
// 危险项（删除 / 强制结束 / 清空）用 Kitty.Danger。
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace KittyTools.Ui;

internal sealed record ActionMenuItem(
    string Glyph,
    string Text,
    string? Shortcut,
    Action Invoke,
    bool Danger = false,
    bool Enabled = true);

internal static class ActionMenu
{
    public static MenuFlyout Build(IEnumerable<ActionMenuItem> items)
    {
        var menu = new MenuFlyout();
        foreach (var entry in items)
        {
            menu.Items.Add(Create(entry));
        }

        return menu;
    }

    public static MenuFlyoutItem Create(ActionMenuItem entry)
    {
        var item = new MenuFlyoutItem
        {
            Text = entry.Text,
            IsEnabled = entry.Enabled,
        };
        if (!string.IsNullOrEmpty(entry.Glyph))
        {
            item.Icon = new FontIcon { Glyph = entry.Glyph };
        }

        if (!string.IsNullOrEmpty(entry.Shortcut))
        {
            item.KeyboardAcceleratorTextOverride = entry.Shortcut;
        }

        if (entry.Danger)
        {
            var danger = Theme.Brush("Kitty.Danger", Theme.BrandPink);
            item.Foreground = danger;
            if (item.Icon is FontIcon icon)
            {
                icon.Foreground = danger;
            }
        }

        item.Click += (_, _) => entry.Invoke();
        return item;
    }
}
