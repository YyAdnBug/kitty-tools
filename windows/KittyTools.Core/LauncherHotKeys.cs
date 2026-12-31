// 启动器里就地给一行设快捷键（PLAN-v69，照 mac LauncherModel+CommandHotKeys.swift 的 LauncherHotKeyItem / hotKeyTarget，4a16eba2；
// 纯函数，配单测）：命令、脚本以外能设的几种，和设置里存的编号（LauncherCommandHotKeys 的键）互换。编号发布后别改：跟着导出、同步走。
// - app:<键>    应用。键是 AppAliases.Key 那种（aumid:… / exe:…），换一台电脑装在别处也认得出
// - web:<编号>  网页搜索（打开启动器、填好「关键词 空格」）、快捷链接（直接打开）
// - action:<编号>  没有全局动作的内置动作（暂停记录、状态屏的一个状态…）；有全局动作的那些不在这里，直接设全局快捷键
// 读到不认识的前缀不注册、原样留着（mac 另有 shortcut:，快捷指令 Windows 没有）。
namespace KittyTools.Core;

public enum LauncherHotKeyKind
{
    App,
    Web,
    Action,
}

public readonly record struct LauncherHotKeyItem(LauncherHotKeyKind Kind, string Value)
{
    private const string AppPrefix = "app:";
    private const string WebPrefix = "web:";
    private const string ActionPrefix = "action:";

    public string Id => Kind switch
    {
        LauncherHotKeyKind.App => AppPrefix,
        LauncherHotKeyKind.Web => WebPrefix,
        _ => ActionPrefix,
    } + Value;

    /// <summary>编号 → 哪一种；命令、脚本的编号（builtin:、system:、script:）和不认识的给 null。</summary>
    public static LauncherHotKeyItem? Parse(string id)
    {
        foreach (var (prefix, kind) in new[]
                 {
                     (AppPrefix, LauncherHotKeyKind.App), (WebPrefix, LauncherHotKeyKind.Web), (ActionPrefix, LauncherHotKeyKind.Action),
                 })
        {
            if (id.Length > prefix.Length && id.StartsWith(prefix, StringComparison.Ordinal))
            {
                return new LauncherHotKeyItem(kind, id[prefix.Length..]);
            }
        }

        return null;
    }
}

/// <summary>眼前的文件是不是上一个词的（mac isStaleFile，对标排查 scripts-A9）。</summary>
public static class LauncherStale
{
    /// <summary>
    /// 新的词还没查到、列表第一条还是上一个词的文件：这时按 Enter 先记下，查到了再执行第一条。自己挪过选中的是看着它按的，不算。
    /// wanted：现在这个词要查的（模式 + 词）；listed：眼前这些行是哪一次查的（null = 还没查到过）。
    /// </summary>
    public static bool IsStale(string? wanted, string? listed, bool movedSelection, bool isFirst)
        => wanted is not null && wanted != listed && !movedSelection && isFirst;
}
