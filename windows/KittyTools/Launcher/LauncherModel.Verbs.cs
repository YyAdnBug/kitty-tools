// 启动器 PLAN-v29 第 8 批加的几样（照 mac 0.10.5 18347b49 B3 C1、4322f41d C4）：
// - 中文叫法接空格当关键词（「退出 微信」「端口 3000」「文件 报告」，Core LauncherCommandTable.Spoken）：被带参数的脚本、网页搜索的关键词、
//   整句对得上的应用 / 内置动作 / 系统命令 / 脚本占着时让给它们（SpokenTaken，mac spokenTaken）。
// - 正在运行的应用那一行的 Ctrl+K：退出（关窗口）、最小化（mac 的「隐藏」）、强制退出（先上膛、再按一次 Enter），同 quit / hide / forcequit；
//   同一个程序开着几份时不给（分不清说的是哪一份，去 quit / forcequit 里挑，那里一份一行，PLAN-v69）
//   那一套（RunningProcesses、RunTarget）；没在运行、商店应用（窗口挂在 ApplicationFrameHost 名下，同 quit 列表不列）不出；资源管理器只能最小化。
// - 「提醒 每天9点 吃药」那一行：Enter 推进 设置 › 提醒 里预填好、还没存的一条（点「添加」才存）。
using KittyTools.Core;

namespace KittyTools;

internal sealed partial class LauncherModel
{
    /// <summary>
    /// 「退出 微信」这类中文叫法接空格的一句被别的占着：带参数的脚本（别名或名字）、网页搜索的关键词，或者整句就对得上一个应用、内置动作、
    /// 系统命令、脚本（「退出 kitty」是「退出 Kitty Tools」那一行）。只打了「退出 」时不看最后这一样：要的是列出来（同 quit 空格）。
    /// </summary>
    private bool SpokenTaken(string query)
    {
        var trimmed = query.Trim();
        if (ScriptText.InvocationFor(query, Scripts, ScriptAlias) is not null || WebSearch.KeywordItem(trimmed, Engines) is not null)
        {
            return true;
        }

        if (trimmed.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries).Length < 2)
        {
            return false;
        }

        var local = (AppCatalog.Instance is { } catalog ? AppsWithAliases(catalog) : Enumerable.Empty<LauncherItem>())
            .Concat(LauncherActions.Items())
            .Concat(SystemCommands.Items(_commands))
            .Concat(Scripts.Select(script => ScriptItem(script)));
        return local.Any(item => LauncherMatch.Score(trimmed, item) > 0);
    }

    /// <summary>应用那一行 Ctrl+K 里的退出 / 最小化 / 强制退出（第 1 节）；这个应用没在运行就没有。</summary>
    private IEnumerable<PaletteItem> RunningAppActions(LauncherItem item)
    {
        if (item.Kind != LauncherKind.App || RunningProcesses.RunningApp(item.ResolvedExe ?? item.Target) is not { } running)
        {
            yield break;
        }

        // 资源管理器只能最小化（关掉它 = 任务栏、桌面一起没了，同 quit 列表不列它）。
        // ponytail: 窗口都已经最小化了也给「最小化」（mac 已经隐藏着的不给）；要分就在 RunningApp 里看 IsIconic
        var explorer = string.Equals(running.Name, "explorer", StringComparison.OrdinalIgnoreCase);
        if (!explorer)
        {
            yield return new PaletteItem(T("退出"), Glyphs.QuitApp, 1, () => Control(item, LauncherMode.Quit));
        }

        yield return new PaletteItem(T("最小化"), Glyphs.Hide, 1, () => Control(item, LauncherMode.Hide));
        if (!explorer)
        {
            yield return new PaletteItem(T("强制退出"), Glyphs.ForceQuit, 1, () => Control(item, LauncherMode.ForceQuit), Danger: true);
        }
    }

    /// <summary>
    /// 对着正在运行的应用退出 / 最小化 / 强制退出（mac control）：同带对象模式那一行（RunTarget），不记使用；强制退出先上膛，
    /// 再按 Enter（或在 Ctrl+K 里再选一次）才放行。按的时候已经不在运行了只响一声。
    /// </summary>
    private void Control(LauncherItem item, LauncherMode mode)
    {
        if (RunningProcesses.RunningApp(item.ResolvedExe ?? item.Target) is not { } process)
        {
            _armed = null;
            Beep();
            return;
        }

        RunTarget(item with { Process = process }, mode, commandKey: false);
    }

    /// <summary>「提醒 每天9点 吃药」那一行：按 Enter 的这一刻再认一遍（「每周」没写星期几的按今天算），推进 设置 › 提醒 里还没存的那一条。</summary>
    private void OpenRepeatingReminder(LauncherItem item)
    {
        if (item.Payload is not { } text || ReminderPhrase.Repeating(text, DateTime.UtcNow, TimeZoneInfo.Local) is not { } draft)
        {
            Beep();
            return;
        }

        Close();
        ShellRuntime.Instance?.OpenNewReminder(
            new Reminder { Id = Guid.NewGuid().ToString().ToUpperInvariant(), Title = draft.Title, Schedule = draft.Schedule });
    }
}
