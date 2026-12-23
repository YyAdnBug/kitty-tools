// 剪贴板 / 启动器底栏的文案（PLAN-v7 §3.1 §3.2，纯函数 + 单测）：左边的状态、右边主动作的动词。
// 动词跟着 LauncherModel.Execute 的分支走：改了哪种结果 Enter 做什么，这里一起改。
namespace KittyTools.Core;

/// <summary>底栏主动作：动词 + 是否危险色（上膛的不可撤销命令）。</summary>
public readonly record struct FooterVerb(string Text, bool Danger);

public static class PanelFooterText
{
    /// <summary>按住 Shift 时剪贴板底栏左边换成这一句。</summary>
    public static string ShiftHint => T("Shift+Enter 粘贴为纯文本");

    /// <summary>打开「默认粘贴为纯文本」后 Shift+Enter 是保留格式（mac 体检 A5）。</summary>
    public static string ShiftHintRich => T("Shift+Enter 保留格式粘贴");

    /// <summary>剪贴板底栏左边：「N 条」，暂停记录时前面加「⏸ 已暂停记录 ·」。</summary>
    public static string ClipStatus(int count, bool paused)
        => paused ? T("⏸ 已暂停记录 · {0} 条", count) : T("{0} 条", count);

    /// <summary>
    /// 搜索 / 筛选过的（PLAN-v39 照 mac ClipBarStatus.countText）：看到的不是全部时写「n / 总数 条」，全部都看得到时同上。
    /// </summary>
    public static string ClipStatus(int count, int total, bool paused)
        => count == total ? ClipStatus(count, paused)
            : paused ? T("⏸ 已暂停记录 · {0} / {1} 条", count, total) : T("{0} / {1} 条", count, total);

    /// <summary>多选时左边的字。</summary>
    public static string ClipSelected(int count) => T("已选 {0} 条", count);

    /// <summary>
    /// 呼出剪贴板面板时说一次上次以来没记下来的复制（PLAN-v29 C3，mac ClipboardPanelModel.skippedText）：几种原因合成一句；都没有是 null。
    /// 攒到下次打开面板才说，可能是几天前的事，所以写「上次以来」、不写「刚才」；太大、读不出的图片也算（PLAN-v40 R203，mac 8dc4b540 U7）。
    /// 底栏一行、后面还跟着「设置…」，原因用短说法。
    /// </summary>
    public static string? ClipSkipped(int sensitive, int tooLarge, int images = 0)
    {
        var reasons = new List<string>();
        if (sensitive > 0)
        {
            reasons.Add(T("疑似密钥"));
        }

        if (tooLarge > 0)
        {
            reasons.Add(T("超长文字"));
        }

        if (images > 0)
        {
            reasons.Add(T("太大的图片"));
        }

        return reasons.Count == 0 ? null : T("上次以来 {0} 条没记录：{1}", sensitive + tooLarge + images, L10n.List(reasons));
    }

    /// <summary>启动器的种类名：行尾和底栏左边是同一个字（照 mac kindTitle）。文件按扩展名（文件夹写「文件夹」）。</summary>
    public static string LauncherKindName(LauncherKind kind, string target) => kind switch
    {
        // 显式键照 mac launcher.kind.*（PLAN-v37 C：同一个中文在别处英文不一样，「设置」「命令」「系统」）
        LauncherKind.App => L10n.Id("launcher.kind.app", "应用"),
        LauncherKind.Setting => L10n.Id("launcher.kind.settings", "设置"),
        LauncherKind.Command => L10n.Id("launcher.kind.system", "系统"),
        LauncherKind.Action => L10n.Id("launcher.kind.command", "命令"),
        LauncherKind.Url => L10n.Id("launcher.kind.url", "网址"),
        LauncherKind.Path => LauncherText.FileKindTitle(target, target.EndsWith('\\')),
        LauncherKind.Search => L10n.Id("launcher.kind.search", "搜索"),
        LauncherKind.Calculation => L10n.Id("launcher.kind.calculation", "计算"),
        LauncherKind.Clip => L10n.Id("launcher.kind.clipboard", "剪贴板"),
        LauncherKind.Translate => L10n.Id("launcher.kind.translate", "翻译"),
        LauncherKind.Process => L10n.Id("launcher.kind.process", "进程"),
        LauncherKind.Ip => L10n.Id("launcher.kind.network", "网络"),
        LauncherKind.Script => L10n.Id("launcher.kind.script", "脚本"),
        // 前台程序的菜单项（PLAN-v32，mac launcher.kind.menuItem）
        LauncherKind.MenuItem => L10n.Id("launcher.kind.menuItem", "菜单项"),
        LauncherKind.Prompt when target.StartsWith("system-", StringComparison.Ordinal) => L10n.Id("launcher.kind.system", "系统"),
        // 脚本下拉参数的选项（PLAN-v18 L1）
        LauncherKind.Prompt when target.StartsWith("script-option:", StringComparison.Ordinal) => L10n.Id("launcher.kind.option", "选项"),
        LauncherKind.Prompt when target == "translate-fy" => L10n.Id("launcher.kind.translate", "翻译"),
        LauncherKind.Prompt when target == ExchangeRates.PromptTarget => L10n.Id("launcher.kind.rates", "汇率"),
        LauncherKind.Prompt when target.StartsWith(ExchangeRates.SuggestionPrefix, StringComparison.Ordinal) => L10n.Id("launcher.kind.currency", "货币"),
        LauncherKind.Prompt when KeepAwakeLauncher.IsKeepAwake(target) => L10n.Id("launcher.kind.keepAwake", "保持唤醒"),
        LauncherKind.Prompt when target.StartsWith(PluginOffers.Prefix, StringComparison.Ordinal) => L10n.Id("launcher.kind.plugin", "插件"),
        // Kitty 自己的设置项（PLAN-v41 R209）和 Windows 设置的页同一个词
        LauncherKind.Prompt when target.StartsWith(SettingsIndex.LauncherPrefix, StringComparison.Ordinal) => L10n.Id("launcher.kind.settings", "设置"),
        // 去系统设置的那一条说明（mac kindTitle：spotlightTarget 归「设置」）
        LauncherKind.Prompt when target == FileSearchHints.SettingsTarget => L10n.Id("launcher.kind.settings", "设置"),
        // 文件搜索的说明行（PLAN-v25 F9）；普通搜索兜底里的「在文件里搜」写「搜索」（PLAN-v41 复查 A4，mac kindTitle 的 .prompt 默认）
        LauncherKind.Prompt when FileSearchHints.IsHint(target) => L10n.Id("launcher.kind.file", "文件"),
        LauncherKind.Prompt => L10n.Id("launcher.kind.search", "搜索"),
        _ => string.Empty,
    };

    /// <summary>
    /// 启动器底栏「动词 ↩」（照 mac primaryAction 的名字）：应用 / 文件「打开」、命令「运行」、网址「打开网址」、计算「粘贴」…；
    /// 上膛的不可撤销命令换成「确认 + 原来的名字」（系统命令写它的标题：「确认清空回收站」）、危险色。
    /// 带对象模式（quit / kill / port…）的名字由 LauncherModel 按模式给。
    /// </summary>
    public static FooterVerb LauncherVerb(LauncherKind kind, string target, bool armed, string title = "")
    {
        var verb = kind switch
        {
            LauncherKind.Action or LauncherKind.Command or LauncherKind.Script => T("运行"),
            LauncherKind.Url => T("打开网址"),
            LauncherKind.Search => T("搜索"),
            LauncherKind.Calculation or LauncherKind.Ip => T("粘贴"),
            LauncherKind.Clip => target.Length == 0 ? T("打开") : T("搜索"),
            LauncherKind.Translate => T("翻译"),
            LauncherKind.Prompt when target.StartsWith("script-option:", StringComparison.Ordinal) => T("选这个"),
            // 保持唤醒那几行、「添加…插件」（PLAN-v20 K1 K2）
            LauncherKind.Prompt when target == KeepAwakeLauncher.Prefix + "stop" => T("停止"),
            LauncherKind.Prompt when target == KeepAwakeLauncher.Prefix + "hint" => T("改一下"),
            LauncherKind.Prompt when KeepAwakeLauncher.IsKeepAwake(target) => T("开始"),
            LauncherKind.Prompt when target.StartsWith(PluginOffers.Prefix, StringComparison.Ordinal) => T("去设置里添加"),
            // 设置项那一行（PLAN-v41 R209，mac 「打开设置」）
            LauncherKind.Prompt when target.StartsWith(SettingsIndex.LauncherPrefix, StringComparison.Ordinal) => T("打开设置"),
            // 汇率的用法提示「填进示例」、货币候选「补全货币」（mac primaryAction，REVIEW R92）
            LauncherKind.Prompt when target == ExchangeRates.PromptTarget => T("填进示例"),
            LauncherKind.Prompt when target.StartsWith(ExchangeRates.SuggestionPrefix, StringComparison.Ordinal) => T("补全货币"),
            LauncherKind.Prompt when target == FileSearchHints.FallbackTarget => T("搜索文件"),
            // 路径模式「还有 N 项」（PLAN-v41 复查 L24，mac「在访达中打开」）
            LauncherKind.Prompt when target.StartsWith(PathBrowse.OpenPrefix, StringComparison.Ordinal) => T("在资源管理器中打开"),
            LauncherKind.Prompt when target == FileSearchHints.ServiceTarget => L10n.Id("launcher.enable", "启用"),
            LauncherKind.Prompt when target == FileSearchHints.SettingsTarget => T("打开设置"),
            LauncherKind.Prompt when target == FileSearchHints.NoneTarget => T("知道了"),
            LauncherKind.Prompt => T("补全关键词"),
            LauncherKind.Process => L10n.Id("launcher.endProcess", "结束"),
            // 前台程序的菜单项（PLAN-v32，mac launcher.menuItem.press）
            LauncherKind.MenuItem => L10n.Id("launcher.menuItem.press", "执行"),
            _ => T("打开"),
        };
        if (armed)
        {
            return new FooterVerb(T("确认{0}", kind == LauncherKind.Command && title.Length > 0 ? title : verb), Danger: true);
        }

        return new FooterVerb(verb, Danger: false);
    }
}
