// 左键点托盘图标、托盘图标的样子、第一次打开做到哪一屏（PLAN-v54，照 mac 0.12.0）。主界面怎么排（HomeOrder 那四个）在 Settings.cs。
namespace KittyTools.Infrastructure;

internal sealed partial class Settings
{
    /// <summary>左键点托盘图标（mac homeOnLeftClick，和 mac 互认）：true 打开主界面（默认）/ false 弹右键那份菜单。</summary>
    public bool HomeOnLeftClick { get; set; } = true;

    /// <summary>托盘图标的样子（mac statusItemStyle，和 mac 互认）："template" 单色剪影、跟着任务栏深浅（默认）/ "color" App 图标的样子。</summary>
    public string StatusItemStyle { get; set; } = "template";

    /// <summary>
    /// 欢迎引导做到哪一屏（mac onboardingScreen）："welcome" / "tray" / "try"（OnboardingRules）；null = 看过了（或者从没开过）。中途退出的下次启动从那一屏接着开。
    /// 这台电脑自己的：不导出、不同步。
    /// </summary>
    public string? OnboardingScreen { get; set; }
}
