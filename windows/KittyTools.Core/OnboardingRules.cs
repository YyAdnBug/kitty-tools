// 首次打开的欢迎引导（PLAN-v54，照 mac Settings/OnboardingView.swift 的几个纯函数）：没走完下次从哪一屏接着开、
// 点「开始使用」时改不改开机启动。界面在 App 的 SettingsWindow.Onboarding.cs。
namespace KittyTools.Core;

public static class OnboardingRules
{
    /// <summary>三屏：欢迎（挑功能）、它住在托盘里、按一下试试（存进 Settings.OnboardingScreen 的值）。</summary>
    public const string Welcome = "welcome";

    public const string Tray = "tray";

    public const string Try = "try";

    /// <summary>上次没走完的从哪一屏接着开：做到哪一屏就从哪一屏起，没记过的、认不得的从头来（mac resume；它停在授权屏、已经都给了的跳过，Windows 没有那一屏）。</summary>
    public static string Resume(string? stored) => stored is Tray or Try ? stored : Welcome;

    /// <summary>
    /// 点「开始使用」时开机启动改成什么（mac loginChange）：true = 打开、false = 关掉、null = 不动。动过勾选框就照它（已经是那样的不重复做）；
    /// 没动过的只有首次、勾着、还没开的去开。mac 的「要批准」那一档 Windows 没有。
    /// </summary>
    public static bool? LoginChange(bool touched, bool wanted, bool firstRun, bool enabled)
    {
        if (touched)
        {
            return wanted == enabled ? null : wanted;
        }

        return firstRun && wanted && !enabled ? true : null;
    }
}
