// 设置 › 剪贴板 第一组「搜索框右边显示收藏和收藏夹」那一行（PLAN-v48，照 mac Settings/ClipboardTab.swift，3c77e725）：默认关，
// 面板位置下面、「选中时原地展开预览」上面；选了卡片样式时变灰（卡片的顶栏一直有这一排）。下次打开面板时生效（每次呼出按设置摆）。
using KittyTools.Infrastructure;
using Microsoft.UI.Xaml.Controls;

namespace KittyTools;

internal sealed partial class SettingsWindow
{
    private Border AddClipboardListTabsRow()
    {
        var settings = SettingsService.Current;
        return Anchor("clipboard.listTabs", AddToggle(T("搜索框右边显示收藏和收藏夹"), T("点一下切换，不用按 Tab 筛选"),
            settings.ClipboardListTabs,
            isOn =>
            {
                settings.ClipboardListTabs = isOn;
                SettingsService.Save();
            }, T("一排是全部、收藏、各个收藏夹和片段，放不下的收进「更多」；Shift+Tab、Ctrl+← Ctrl+→ 也能换。关着时收藏和收藏夹照旧按 Tab 筛选，Shift+Tab 在全部、收藏、片段之间换。卡片样式的顶栏一直有这一排。")));
    }
}
