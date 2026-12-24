// 反馈用的环境信息（PLAN-v29 G6 G7，照 mac Settings/AboutTab.swift 的 environment / feedbackURL，0.10.5 e772f475 产品体检 P2 P3）：
// 关于页「拷贝环境信息」拷的、「反馈问题」和闪退后的「反馈」预填的（更新走 GitCode 时闪退后「拷贝崩溃信息」拷的）、诊断包 environment.txt 开头的
// 是同一份（拼法在 Core FeedbackLink.Environment）——版本和构建号、Release / Beta / Dev、芯片、系统、界面语言、开着的功能和添加了的插件
// （写 id，同 mac Feature 的 rawValue）。不带路径、用户名、密钥、服务地址。
using System.Diagnostics;
using System.Runtime.InteropServices;
using KittyTools.Core;

namespace KittyTools;

internal static class FeedbackInfo
{
    /// <summary>
    /// 正在跑的是哪一版：exe 的 ProductVersion（版本号、构建号、是不是测试版，Core UpdateReleases.Running）；读不出来用程序集版本的三段。
    /// </summary>
    public static AppVersion App { get; } = ReadApp();

    /// <summary>这一版（三段：0.5.0）。</summary>
    public static string Version => App.Version;

    /// <summary>哪种包（mac channel）：开发版、测试版（build-beta.ps1 打的）、正式版。</summary>
    public static string Channel =>
#if DEBUG
        "Dev";
#else
        App.Beta ? "Beta" : "Release";
#endif

    private static string Architecture => RuntimeInformation.ProcessArchitecture == System.Runtime.InteropServices.Architecture.Arm64 ? "ARM64" : "x64";

    /// <summary>日志第一行（Log.Initialize）：那时设置还没读，只写包和系统。</summary>
    public static string Running()
        => $"version={Version} build={App.Build ?? "-"} channel={Channel} arch={Architecture} os={System.Environment.OSVersion.Version}";

    private static AppVersion ReadApp()
    {
        var fallback = typeof(FeedbackInfo).Assembly.GetName().Version?.ToString(3) ?? "0.0.0";
        try
        {
            return UpdateReleases.Running(
                System.Environment.ProcessPath is { } path ? FileVersionInfo.GetVersionInfo(path).ProductVersion : null, fallback);
        }
        catch (Exception)
        {
            // 自己的 exe 读不到版本资源（被占着、网络盘断了）：只认三段的版本号
            return new AppVersion(fallback);
        }
    }

    /// <summary>环境信息那六行。语言是界面用的那一种（mac preferredLocalizations），不是系统的。</summary>
    public static string Environment()
        => FeedbackLink.Environment(
            Version,
            App.Build ?? "-",
            Channel,
            Architecture,
            FeedbackLink.OsName(System.Environment.OSVersion.Version),
            L10n.IsEnglish ? "en" : "zh-Hans",
            Features.Listed.Where(Features.IsOn).Select(MacId),
            Features.Plugins.Where(Features.IsOn).Select(MacId));

    /// <summary>新建问题的网址（GitHub），预填环境信息；闪退后的「反馈」另带异常和前几帧。diagnostics：诊断包已经导到桌面了。</summary>
    public static string IssueUrl(bool diagnostics, FeedbackLink.Crash? crash = null)
        => FeedbackLink.IssueUrl(Version, Environment(), crash, diagnostics);

    /// <summary>闪退后「拷贝崩溃信息」拷的那一段：同反馈页预填的标题和正文，帧不砍（mac AboutTab.crashText）。</summary>
    public static string CrashText(bool diagnostics, FeedbackLink.Crash? crash)
        => FeedbackLink.CrashText(Version, Environment(), crash, diagnostics);

    /// <summary>功能写 mac 的 rawValue：Windows 只有录制的键不一样（recording → record），别的同名。</summary>
    private static string MacId(Feature feature) => feature == Feature.Recording ? "record" : Features.Key(feature);
}
