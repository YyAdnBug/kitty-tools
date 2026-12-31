// 截完一键贴进 App（PLAN-v63，mac 9a833139 Screenshot/ShotPaste.swift）：菜单里列哪几个、记住贴过的几个（纯函数，配单测）。
// 应用用 exe 名认（小写、不带路径，同「按应用停用快捷键」）。
namespace KittyTools.Core;

public static class ShotPasteRules
{
    /// <summary>菜单里最多几个、记住最近几个。</summary>
    public const int Listed = 8, Kept = 5;

    /// <summary>贴过的（还开着的）在前，再是屏幕上从前到后，最后别的开着的；不重复。</summary>
    public static List<string> Order(IEnumerable<string> remembered, IReadOnlyList<string> onScreen, IReadOnlyList<string> running)
    {
        var open = onScreen.Concat(running).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return remembered.Where(open.Contains).Concat(onScreen).Concat(running).Distinct(StringComparer.OrdinalIgnoreCase).Take(Listed).ToList();
    }

    /// <summary>刚贴过 exe：放到最前面，留最近 5 个。</summary>
    public static List<string> Remember(string exe, IEnumerable<string> remembered)
        => remembered.Prepend(exe).Distinct(StringComparer.OrdinalIgnoreCase).Take(Kept).ToList();
}
