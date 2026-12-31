// 录快捷键时和谁撞了（PLAN-v23 H3，照 mac HotKeyRecorder.save / saveCommand，纯函数配单测）：
// 全局动作的组合不许和别的全局动作一样——关着的功能的键也算（不然它重新打开时两个动作抢同一个组合，后注册的那个失败），
// 话里写明它关着；也不许和启动器某条命令的快捷键一样。命令那边反过来查（和全局、和别的命令）。连按两下存成（键，无修饰）照样比。
// 撞了带上是谁占着（PLAN-v73 R462，mac HotKeyNote.reassign）：「改给这个」清掉它的、再照常存一次，还和第三个撞就接着说下一个。
namespace KittyTools.Core;

/// <summary>一个全局动作此刻的键：OffFeature = 它的功能关着时那个功能的名字（开着为 null）。</summary>
public readonly record struct HotKeyOwner(string Action, string Title, uint VirtualKey, HotKeyModifiers Modifiers, string? OffFeature = null);

/// <summary>一条启动器命令此刻的键。</summary>
public readonly record struct CommandKeyOwner(string Id, string Title, uint VirtualKey, HotKeyModifiers Modifiers);

/// <summary>一个组合（没设键是 VirtualKey 0）。</summary>
public readonly record struct HotKeyChord(uint VirtualKey, HotKeyModifiers Modifiers);

/// <summary>撞上的那一个：行下面的橙字，和「改给这个」要清掉的全局动作 / 启动器命令（都是 null = 只说、不给换）。</summary>
public readonly record struct HotKeyConflict(string Text, string? Action = null, string? Command = null)
{
    public bool CanReassign => Action is not null || Command is not null;
}

public static class HotKeyConflicts
{
    /// <summary>
    /// 录快捷键查重算不算这个动作（PLAN-v55，mac HotKeyAction.checkedForDuplicates，97bc73f8）：没添加的插件还带着默认键的不算——看不见也清不掉，
    /// 不该挡住别处录同一个组合（窗口布局一套十八个 Ctrl+Alt）；添加时它的默认键让给别处设了的（DefaultYields）。关着的功能、自己改过键的照旧算。
    /// </summary>
    public static bool Counts(bool isPlugin, bool added, bool isDefault) => !isPlugin || added || !isDefault;

    /// <summary>
    /// 插件动作的默认键让不让（mac HotKeyAction.resolve 的 taken）：current 还是默认键、别的动作自己设了 / 启动器命令设了同一个组合（others），
    /// 就让给它、这个当没设——不然没添加时录给别处的键，添加后两边抢，后注册的那个失败。
    /// </summary>
    public static bool DefaultYields(HotKeyChord current, HotKeyChord definition, IEnumerable<HotKeyChord> others)
        => current.VirtualKey != 0 && current == definition && others.Contains(current);

    /// <summary>启动器自己的那个动作：换走了就没有键能打开它，只说和它重复、不给换（mac HotKeyRecorder.problem）。</summary>
    private const string LauncherAction = "launcher";

    /// <summary>给全局动作 action 录 (virtualKey, modifiers)：撞了返回那一行下面的橙字和「改给这个」清掉谁，没撞 null。</summary>
    public static HotKeyConflict? ForGlobal(
        string action, uint virtualKey, HotKeyModifiers modifiers, IEnumerable<HotKeyOwner> globals, IEnumerable<CommandKeyOwner> commands)
        => Find(action, null, virtualKey, modifiers, globals, commands);

    /// <summary>给启动器命令 id 录：和全局动作（关着的也算）、和别的命令都不许一样。</summary>
    public static HotKeyConflict? ForCommand(
        string id, uint virtualKey, HotKeyModifiers modifiers, IEnumerable<HotKeyOwner> globals, IEnumerable<CommandKeyOwner> commands)
        => Find(null, id, virtualKey, modifiers, globals, commands);

    /// <summary>全局动作、启动器命令同一套说法（mac 0.12 起）：先全局动作、再命令，只说碰到的第一个。</summary>
    private static HotKeyConflict? Find(
        string? action, string? id, uint virtualKey, HotKeyModifiers modifiers, IEnumerable<HotKeyOwner> globals, IEnumerable<CommandKeyOwner> commands)
    {
        if (virtualKey == 0)
        {
            return null;
        }

        foreach (var other in globals)
        {
            if (other.Action != action && other.VirtualKey == virtualKey && other.Modifiers == modifiers)
            {
                return new HotKeyConflict(
                    other.OffFeature is { } feature ? T("和「{0}」重复（{1}已关闭）", other.Title, feature) : T("和「{0}」重复", other.Title),
                    Action: other.Action == LauncherAction ? null : other.Action);
            }
        }

        foreach (var command in commands)
        {
            if (command.Id != id && command.VirtualKey == virtualKey && command.Modifiers == modifiers)
            {
                return new HotKeyConflict(T("和启动器里的「{0}」重复", command.Title), Command: command.Id);
            }
        }

        return null;
    }
}
