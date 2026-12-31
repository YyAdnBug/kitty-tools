// 窗口布局（插件，PLAN-v55）十九个动作和插件自己的符号：图标字体里的窗格那一套（E650 起，PLAN-v75 从自己拼的路径换过来），一个动作对 mac 的哪一个
// 见 icons/ui/codepoints.txt。两两不同（快捷键页、启动器里一眼分得出，单测查）。
namespace KittyTools.Core;

public static class WindowLayoutGlyphs
{
    /// <summary>插件的图标：四格窗格（mac rectangle.split.2x2.fill）。</summary>
    public const string Plugin = "\uE650";

    private static readonly Dictionary<string, string> Glyphs = new(StringComparer.Ordinal)
    {
        [WindowLayoutActions.LeftHalf] = "\uE651",
        [WindowLayoutActions.RightHalf] = "\uE652",
        [WindowLayoutActions.TopHalf] = "\uE653",
        [WindowLayoutActions.BottomHalf] = "\uE654",
        [WindowLayoutActions.TopLeft] = "\uE655",
        [WindowLayoutActions.TopRight] = "\uE656",
        [WindowLayoutActions.BottomLeft] = "\uE657",
        [WindowLayoutActions.BottomRight] = "\uE658",
        [WindowLayoutActions.FirstThird] = "\uE659",
        [WindowLayoutActions.CenterThird] = "\uE65A",
        [WindowLayoutActions.LastThird] = "\uE65B",
        // 三分之二借半边实心的（同 mac）
        [WindowLayoutActions.FirstTwoThirds] = "\uE65C",
        [WindowLayoutActions.LastTwoThirds] = "\uE65D",
        [WindowLayoutActions.Maximize] = "\uE65E",
        [WindowLayoutActions.AlmostMaximize] = "\uE65F",
        [WindowLayoutActions.Center] = "\uE660",
        [WindowLayoutActions.Restore] = "\uE7A7",
        [WindowLayoutActions.PreviousDisplay] = "\uE661",
        [WindowLayoutActions.NextDisplay] = "\uE662",
    };

    /// <summary>这个动作的符号；不是窗口布局的给插件那个。</summary>
    public static string For(string action) => Glyphs.GetValueOrDefault(action, Plugin);
}
