// 第一次打开的引导（PLAN-v54，照 mac 0.12.0 Settings/OnboardingView.swift 的几个纯函数）：第一屏请他按哪个键、没走完下次从哪一屏接着开、
// 点「开始使用」时改不改开机启动。界面在 App 的 SettingsWindow.Onboarding.cs。
namespace KittyTools.Core;

public static class OnboardingRules
{
    /// <summary>第一屏「按一下，看看你复制过什么」、第二屏「还有这几个」（存进 Settings.OnboardingScreen 的值）。</summary>
    public const string First = "first";

    public const string Try = "try";

    /// <summary>第一屏请他按哪个（mac first(usable:)）：剪贴板；它用不了（功能关着、没设键、没注册上）时换启动器、截图，都用不了是 null（直接第二屏）。</summary>
    public static string? Asks(Func<string, bool> usable) => new[] { "clipboard", "launcher", "screenshot" }.FirstOrDefault(usable);

    /// <summary>上次没走完的从哪一屏接着开：认不得的、没记过的从头来（mac Screen(rawValue:) ?? .welcome）。</summary>
    public static string Resume(string? stored) => stored == Try ? Try : First;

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
