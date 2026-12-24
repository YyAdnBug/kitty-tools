// 关于页「反馈问题」（PLAN-v11 F10，mac X14）：打开 GitHub 上新建问题的页面，预填环境信息，不带任何用户数据（剪贴板、原文、路径、日志都不带）。
// PLAN-v29 R126（照 mac AboutTab.environment / feedbackURL，e772f475 产品体检 P2 P3）：
// - Environment：「拷贝环境信息」拷的、「反馈问题」和闪退后的「反馈」预填的是同一份——版本（构建号，Release / Beta / Dev）、芯片、系统、
//   界面语言、开着的功能和添加了的插件（写 id，同 mac Feature 的 rawValue）。不带路径、用户名、密钥、服务地址。
// - IssueUrl 带 crash 时：标题写上异常，正文另带闪退的那一版和崩溃时的前几帧；网址超过 MaxUrlLength 时帧从后往前砍。
// - CrashText（PLAN-v45 复查，mac 5e563b04 U5）：同一段标题和正文、帧不砍，给更新走 GitCode 的「拷贝崩溃信息」。
// - diagnostics（PLAN-v58，mac 4329292c 日志方案 D2）：先导出了诊断包（App/Diagnostics.cs），正文多一句「诊断包已存到桌面…拖进来就行」，
//   闪退的摘要包里有，不再让人去翻 logs 文件夹；没导成的照旧说。
// 纯函数，配单测。几行字跟界面语言（PLAN-v37 收尾，同 mac String(localized:)），单测是中文。
namespace KittyTools.Core;

public static class FeedbackLink
{
    public const string NewIssue = "https://github.com/YyAdnBug/kitty-tools/issues/new";

    /// <summary>反馈页的网址最长多少字（GitHub 新建问题的网址超过 8 KB 左右就不收；汉字编码后一个占 9 个字；同 mac maxURLLength）。</summary>
    public const int MaxUrlLength = 6000;

    /// <summary>闪退时预填的那几样：异常（类型）、闪退的那一版、崩溃时的前几帧（一帧一行）。</summary>
    public sealed record Crash(string Exception, string Version, IReadOnlyList<string> Frames);

    /// <summary>
    /// 环境信息（mac environment，六行同名同序）：「版本：Kitty Tools 0.7.0（20261222.0630，Release）」「芯片：x64」「系统：…」「语言：zh-Hans」
    /// 「功能：clipboard, launcher, …」「插件：keepAwake」；一个都没开的写「-」。
    /// </summary>
    public static string Environment(
        string appVersion, string build, string channel, string chip, string osName, string language,
        IEnumerable<string> features, IEnumerable<string> plugins)
    {
        static string Ids(IEnumerable<string> ids)
        {
            var list = ids.ToList();
            return list.Count == 0 ? "-" : string.Join(", ", list);
        }

        return string.Join('\n',
            T("版本：Kitty Tools {0}（{1}，{2}）", appVersion, build, channel),
            T("芯片：{0}", chip),
            T("系统：{0}", osName),
            T("语言：{0}", language),
            T("功能：{0}", Ids(features)),
            T("插件：{0}", Ids(plugins)));
    }

    /// <summary>
    /// 新建问题的地址（mac feedbackURL）：标题「[Windows 版本] 」（闪退时后面接异常），正文是环境信息、（闪退的那一版和前几帧）、
    /// 诊断包或者崩溃记录在哪、两行要填的。网址超过 MaxUrlLength 时帧从后往前砍，砍光了照样给。
    /// </summary>
    public static string IssueUrl(string appVersion, string environment, Crash? crash = null, bool diagnostics = false)
    {
        var frames = crash?.Frames.ToList() ?? new List<string>();
        while (true)
        {
            // EscapeDataString 把「+」也编成 %2B（GitHub 会把查询串里的 + 当空格），同 mac 的处理
            var url = $"{NewIssue}?title={Uri.EscapeDataString(Title(appVersion, crash))}&body={Uri.EscapeDataString(Body(environment, crash, frames, diagnostics))}";
            if (frames.Count == 0 || url.Length <= MaxUrlLength)
            {
                return url;
            }

            frames.RemoveAt(frames.Count - 1);
        }
    }

    /// <summary>
    /// 闪退后「拷贝崩溃信息」写进剪贴板的那一段（mac AboutTab.crashText，5e563b04 U5：更新走 GitCode 的多半打不开 GitHub）：
    /// 反馈页预填的标题 + 空一行 + 正文，帧不砍（不进网址）。
    /// </summary>
    public static string CrashText(string appVersion, string environment, Crash? crash, bool diagnostics = false)
        => Title(appVersion, crash) + "\n\n" + Body(environment, crash, crash?.Frames ?? Array.Empty<string>(), diagnostics);

    /// <summary>反馈的标题：「[Windows 0.5.0] 异常」（mac feedbackTitle）。</summary>
    private static string Title(string appVersion, Crash? crash) => $"[Windows {appVersion}] {crash?.Exception ?? string.Empty}";

    /// <summary>反馈的正文：环境信息、闪退的异常和那一版、给出的那几帧、诊断包在哪、两行要填的（mac feedbackBody）。</summary>
    private static string Body(string environment, Crash? crash, IReadOnlyList<string> frames, bool diagnostics)
    {
        var body = environment + "\n\n";
        if (crash is not null)
        {
            body += T("闪退：{0}，版本 {1}", crash.Exception, crash.Version) + "\n";
            if (frames.Count > 0)
            {
                body += "```\n" + string.Join('\n', frames) + "\n```\n";
            }

            if (!diagnostics)
            {
                body += T("完整的崩溃记录在 logs 文件夹（crash-*.log），能直接拖进来") + "\n\n";
            }
        }

        if (diagnostics)
        {
            body += T("诊断包已存到桌面（资源管理器里选中了），拖进来就行") + "\n\n";
        }

        return body + T("遇到了什么：\n\n怎么能重现：\n");
    }

    /// <summary>系统的名字：「Windows 11 10.0.22631」（10.0 的内部版本号 22000 起是 Windows 11）。</summary>
    public static string OsName(Version version)
        => $"Windows {(version.Major == 10 && version.Build >= 22000 ? "11" : "10")} {version.Major}.{version.Minor}.{version.Build}";
}
