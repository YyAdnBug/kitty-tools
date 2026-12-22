// 录快捷键时和谁撞了（PLAN-v23 H3，照 mac HotKeyRecorder.save / saveCommand，纯函数配单测）：
// 全局动作的组合不许和别的全局动作一样——关着的功能的键也算（不然它重新打开时两个动作抢同一个组合，后注册的那个失败），
// 话里写明它关着；也不许和启动器某条命令的快捷键一样。命令那边反过来查（和全局、和别的命令）。连按两下存成（键，无修饰）照样比。
namespace KittyTools.Core;

/// <summary>一个全局动作此刻的键：OffFeature = 它的功能关着时那个功能的名字（开着为 null）。</summary>
public readonly record struct HotKeyOwner(string Action, string Title, uint VirtualKey, HotKeyModifiers Modifiers, string? OffFeature = null);

/// <summary>一条启动器命令此刻的键。</summary>
public readonly record struct CommandKeyOwner(string Id, string Title, uint VirtualKey, HotKeyModifiers Modifiers);

/// <summary>一个组合（没设键是 VirtualKey 0）。</summary>
public readonly record struct HotKeyChord(uint VirtualKey, HotKeyModifiers Modifiers);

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

    /// <summary>给全局动作 action 录 (virtualKey, modifiers)：撞了返回那一行下面的橙字，没撞 null。</summary>
    public static string? ForGlobal(
        string action, uint virtualKey, HotKeyModifiers modifiers, IEnumerable<HotKeyOwner> globals, IEnumerable<CommandKeyOwner> commands)
    {
        if (virtualKey == 0)
        {
            return null;
        }

        foreach (var other in globals)
        {
            if (other.Action != action && other.VirtualKey == virtualKey && other.Modifiers == modifiers)
            {
                return other.OffFeature is { } feature ? T("和「{0}」重复（{1}已关闭）", other.Title, feature) : T("和「{0}」重复", other.Title);
            }
        }

        foreach (var command in commands)
        {
            if (command.VirtualKey == virtualKey && command.Modifiers == modifiers)
            {
                return T("和启动器命令「{0}」重复", command.Title);
            }
        }

        return null;
    }

    /// <summary>给启动器命令 id 录：和全局动作（关着的也算）、和别的命令都不许一样。</summary>
    public static string? ForCommand(
        string id, uint virtualKey, HotKeyModifiers modifiers, IEnumerable<HotKeyOwner> globals, IEnumerable<CommandKeyOwner> commands)
    {
        if (virtualKey == 0)
        {
            return null;
        }

        foreach (var other in globals)
        {
            if (other.VirtualKey == virtualKey && other.Modifiers == modifiers)
            {
                return other.OffFeature is { } feature ? T("和全局快捷键「{0}」重复（{1}已关闭）", other.Title, feature) : T("和全局快捷键「{0}」重复", other.Title);
            }
        }

        foreach (var command in commands)
        {
            if (command.Id != id && command.VirtualKey == virtualKey && command.Modifiers == modifiers)
            {
                return T("和命令「{0}」重复", command.Title);
            }
        }

        return null;
    }
}
