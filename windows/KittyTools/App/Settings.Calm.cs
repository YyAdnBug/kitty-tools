// 主界面、托盘图标、第一次打开的设置（PLAN-v54，照 mac 0.12.0 界面做减法 B1 B2 和 B6）。别的主界面设置（HomeOrder 那四个）在 Settings.cs。
namespace KittyTools.Infrastructure;

internal sealed partial class Settings
{
    /// <summary>
    /// 常用（mac homeFavorites）：主界面最上面一排和托盘右键菜单第一组读的都是它，一行一个动作名，最多 5 个；读的时候过 Core
    /// HomeLayout.Favorites、不信它，空的 = 一个都没有。动作名是 Windows 的，只在 Windows 之间同步（C 组，同 HomeOrder）。
    /// 升级上来、排过主界面的在 SettingsService.Load（Version 6）按排法换一次。
    /// </summary>
    public string HomeFavorites { get; set; } = Core.HomeLayout.DefaultFavorites;

    /// <summary>左键点托盘图标（mac homeOnLeftClick，和 mac 互认）：true 打开主界面（默认）/ false 弹右键那份菜单。</summary>
    public bool HomeOnLeftClick { get; set; } = true;

    /// <summary>托盘图标的样子（mac statusItemStyle，和 mac 互认）："template" 单色剪影、跟着任务栏深浅（默认）/ "color" App 图标的样子。</summary>
    public string StatusItemStyle { get; set; } = "template";

    /// <summary>
    /// 欢迎引导做到哪一屏（mac onboardingScreen）："first" / "try"；null = 看过了（或者从没开过）。中途退出的下次启动从那一屏接着开。
    /// 这台电脑自己的：不导出、不同步。
    /// </summary>
    public string? OnboardingScreen { get; set; }
}
