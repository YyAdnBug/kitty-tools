// 启动器里就地给一行设快捷键（PLAN-v69，照 mac LauncherModel+CommandHotKeys.swift 的 hotKeyTarget / editHotKey，4a16eba2）：
// Ctrl+K / 右键「设置快捷键…」，列表原地换成一小页（LauncherHotKeyPage），一出来就在录。有全局动作的内置动作直接设全局快捷键；命令、脚本、
// 应用、网页搜索、快捷链接、别的内置动作存进「命令的快捷键」那张表（LauncherCommandKeys，编号见 Core LauncherHotKeyItem）。
// 会消失的（文件、剪贴板条目、窗口、菜单项、书签）和 quit / hide 这些模式里列的没有这一项。
using KittyTools.Core;
using KittyTools.Infrastructure;

namespace KittyTools;

/// <summary>正在给哪一行设：全局动作 Action 或启动器里的一条 CommandId（二选一），给人看的名字。</summary>
internal sealed record LauncherHotKeyEdit(LauncherItem Item, string? Action, string? CommandId, string Title)
{
    /// <summary>现在的键，界面上的写法（Ctrl+K 那一行右边的小字）；没设是 null。</summary>
    public string? Current
    {
        get
        {
            var binding = Action is { } action
                ? SettingsDefaults.EffectiveBinding(SettingsService.Current, action)
                : LauncherCommandKeys.BindingOf(CommandId ?? string.Empty) ?? default;
            return binding.VirtualKey == 0 ? null : HotKeyRules.Display(binding.VirtualKey, binding.Modifiers);
        }
    }
}

internal sealed partial class LauncherModel
{
    /// <summary>录快捷键那一页；null = 结果列表。</summary>
    public LauncherHotKeyEdit? HotKeyEdit { get; private set; }

    /// <summary>那一页开了、关了（面板换过去、换回来）。</summary>
    public Action HotKeyEditChanged { get; set; } = () => { };

    /// <summary>这一行能设快捷键的话，设的是哪一个（mac hotKeyTarget）；不能设给 null。</summary>
    public LauncherHotKeyEdit? HotKeyTarget(LauncherItem item)
    {
        LauncherHotKeyEdit Command(string id, string title) => new(item, null, id, title);

        if (CommandIdFor(item) is { } command && LauncherCommandKeys.Rows.Any(row => row.Id == command))
        {
            // 关键词命令那一行的标题是一句用法，写命令的名字
            return Command(command, item.Kind == LauncherKind.Prompt ? LauncherCommandKeys.TitleOf(command) : item.Title);
        }

        switch (item.Kind)
        {
            case LauncherKind.App when !Mode.ListsApps() && !Mode.ListsProcesses() && item.AliasKey is { Length: > 0 } key:
                return Command(new LauncherHotKeyItem(LauncherHotKeyKind.App, key).Id, item.Title);
            case LauncherKind.Action when !ReminderLauncher.IsReminder(item.Target):
                if (!LauncherActions.IsStatusPreset(item.Target) && item.HotKeyAction is { } action)
                {
                    return new LauncherHotKeyEdit(item, action, null, item.Title);
                }

                return LauncherActions.HotKeyValue(item.Target) is { } value
                    ? Command(new LauncherHotKeyItem(LauncherHotKeyKind.Action, value).Id, item.Title)
                    : null;
            case LauncherKind.Prompt:
                return Engines.FirstOrDefault(engine => !engine.IsQuicklink && engine.Id == item.Target) is { } search
                    ? Command(new LauncherHotKeyItem(LauncherHotKeyKind.Web, search.Id).Id, WebSearch.DisplayName(search))
                    : null;
            case LauncherKind.Url or LauncherKind.Path when !item.IsFileResult:
                foreach (var link in Engines.Where(engine => engine.IsQuicklink))
                {
                    if (WebSearch.QuicklinkItems(new[] { link }).FirstOrDefault() is { } row && row.Kind == item.Kind && row.Target == item.Target)
                    {
                        return Command(new LauncherHotKeyItem(LauncherHotKeyKind.Web, link.Id).Id, WebSearch.DisplayName(link));
                    }
                }

                return null;
            default:
                return null;
        }
    }

    /// <summary>Ctrl+K「设置快捷键…」：列表换成录制页。</summary>
    public void EditHotKey(LauncherHotKeyEdit edit)
    {
        _armed = null;
        HotKeyEdit = edit;
        HotKeyEditChanged();
        Log.Info($"launcher.hotkey-edit kind={(edit.Action is null ? "command" : "global")}");
    }

    /// <summary>离开录制页（Esc、收起面板、打字）：停录、恢复热键由面板那一页做。</summary>
    public void CloseHotKeyEdit(bool redraw = true)
    {
        if (HotKeyEdit is null)
        {
            return;
        }

        HotKeyEdit = null;
        if (redraw)
        {
            HotKeyEditChanged();
        }
    }
}
