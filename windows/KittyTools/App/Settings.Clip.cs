// 剪贴板这一块后来加的设置（PLAN-v48）：Settings 的分部文件，几块并行时不都往 Settings.cs 末尾加。
// 字段名进了 settings.json，以后别改。
namespace KittyTools.Infrastructure;

internal sealed partial class Settings
{
    /// <summary>
    /// 列表样式的搜索框右边摆一排范围标签：全部 · 收藏 · 各个收藏夹 · 片段（设置 › 剪贴板「搜索框右边显示收藏和收藏夹」；PLAN-v48，
    /// mac clipboardListTabs，跟着导出导入和同步）。默认关 = 原来的样子（范围、收藏夹是搜索框里的粉色标签，按 Tab 筛选）；
    /// 卡片样式的顶栏一直有这一排，不看它。每次打开面板时按它摆。
    /// </summary>
    public bool ClipboardListTabs { get; set; }

    /// <summary>
    /// 剪贴板面板固定着：点别处不收起（底栏图钉 / Ctrl+P），下次呼出、重开都还是这样（mac clipboardHideOnUnfocus，那边存的是反过来的）。
    /// 只留在这台电脑：不导出、不同步（同翻译浮窗的 TranslatePinned）。
    /// </summary>
    public bool ClipboardPinned { get; set; }
}
