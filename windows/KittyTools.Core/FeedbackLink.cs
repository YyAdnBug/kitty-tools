// 关于页「反馈问题」（PLAN-v11 F10，mac X14）：打开 GitHub 上新建问题的页面，预填环境信息，不带任何用户数据（剪贴板、原文、路径、日志都不带）。
// PLAN-v29 R126（照 mac AboutTab.environment / feedbackURL，e772f475 产品体检 P2 P3）：
// - Environment：「拷贝环境信息」拷的、「反馈问题」和闪退后的「反馈」预填的是同一份——版本（Release / Dev）、架构、系统、界面语言、
//   开着的功能和添加了的插件（写 id，同 mac Feature 的 rawValue）。不带路径、用户名、密钥、服务地址。
// - IssueUrl 带 crash 时：标题写上异常，正文另带闪退的那一版和崩溃时的前几帧；网址超过 MaxUrlLength 时帧从后往前砍。
// 纯函数，配单测。
namespace KittyTools.Core;

public static class FeedbackLink
{
    public const string NewIssue = "https://github.com/YyAdnBug/kitty-tools/issues/new";

    /// <summary>反馈页的网址最长多少字（GitHub 新建问题的网址超过 8 KB 左右就不收；汉字编码后一个占 9 个字；同 mac maxURLLength）。</summary>
    public const int MaxUrlLength = 6000;

    /// <summary>闪退时预填的那几样：异常（类型）、闪退的那一版、崩溃时的前几帧（一帧一行）。</summary>
    public sealed record Crash(string Exception, string Version, IReadOnlyList<string> Frames);

    /// <summary>
    /// 环境信息（mac environment）：六行，「版本：Kitty Tools 0.6.0（Windows x64，Release）」「系统：…」「语言：zh-CN」
    /// 「功能：clipboard, launcher, …」「插件：keepAwake」；一个都没开的写「-」。
    /// </summary>
    public static string Environment(
        string appVersion, string architecture, string channel, string osName, string language,
        IEnumerable<string> features, IEnumerable<string> plugins)
    {
        static string Ids(IEnumerable<string> ids)
        {
            var list = ids.ToList();
            return list.Count == 0 ? "-" : string.Join(", ", list);
        }

        return string.Join('\n',
            $"版本：Kitty Tools {appVersion}（Windows {architecture}，{channel}）",
            $"系统：{osName}",
            $"语言：{language}",
            $"功能：{Ids(features)}",
            $"插件：{Ids(plugins)}");
    }

    /// <summary>新建问题的地址（只有版本和系统，0.1.1 起的老写法；新的调用方用 IssueUrl）。</summary>
    public static string Url(string appVersion, string architecture, string osName)
    {
        var title = $"[Windows {appVersion}] ";
        var body = $"版本：Kitty Tools {appVersion}（Windows {architecture}）\n系统：{osName}\n\n遇到了什么：\n\n怎么能重现：\n";
        return $"{NewIssue}?title={Uri.EscapeDataString(title)}&body={Uri.EscapeDataString(body)}";
    }

    /// <summary>
    /// 新建问题的地址（mac feedbackURL）：标题「[Windows 版本] 」（闪退时后面接异常），正文是环境信息、（闪退的那一版和前几帧、
    /// 崩溃记录在哪）、两行要填的。网址超过 MaxUrlLength 时帧从后往前砍，砍光了照样给。
    /// </summary>
    public static string IssueUrl(string appVersion, string environment, Crash? crash = null)
    {
        var frames = crash?.Frames.ToList() ?? new List<string>();
        while (true)
        {
            var body = environment + "\n\n";
            if (crash is not null)
            {
                body += $"闪退：{crash.Exception}，版本 {crash.Version}\n";
                if (frames.Count > 0)
                {
                    body += "```\n" + string.Join('\n', frames) + "\n```\n";
                }

                body += "完整的崩溃记录在 logs 文件夹（crash-*.log），能直接拖进来\n\n";
            }

            body += "遇到了什么：\n\n怎么能重现：\n";
            var title = $"[Windows {appVersion}] {crash?.Exception ?? string.Empty}";
            // EscapeDataString 把「+」也编成 %2B（GitHub 会把查询串里的 + 当空格），同 mac 的处理
            var url = $"{NewIssue}?title={Uri.EscapeDataString(title)}&body={Uri.EscapeDataString(body)}";
            if (frames.Count == 0 || url.Length <= MaxUrlLength)
            {
                return url;
            }

            frames.RemoveAt(frames.Count - 1);
        }
    }

    /// <summary>系统的名字：「Windows 11 10.0.22631」（10.0 的内部版本号 22000 起是 Windows 11）。</summary>
    public static string OsName(Version version)
        => $"Windows {(version.Major == 10 && version.Build >= 22000 ? "11" : "10")} {version.Major}.{version.Minor}.{version.Build}";
}
