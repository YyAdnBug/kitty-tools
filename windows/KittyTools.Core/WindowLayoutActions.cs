// 窗口布局（插件，PLAN-v55；照 mac HotKeyAction.windowLayoutActions，2acf3a92）的十九个动作：名字（中文，显示时 T）、默认键、启动器里的别名。
// 顺序就是快捷键页、托盘子菜单、速查表的顺序；动作名照 mac。配单测 WindowPlacementTests。
// 默认键照 mac 的 ⌃⌥ 一整套换成 Ctrl+Alt，逐个核过（PLAN-v55 §2）：只有换屏的两个换了——mac 是 ⌃⌥⌘← / →，Windows 的全局快捷键不收 Win，
// 换成 Ctrl+Alt+Shift+← / →。几乎最大化同 mac 不设。
// Ctrl+Alt 在 Windows 上有两样东西也在用，这时让给它们、不注册（YieldsCtrlAlt，同 mac 让给旁白）：
// - AltGr 键盘布局（德语、法语、波兰语……）上 AltGr = Ctrl+Alt：按这个键打得出字的（AltGr+E = €）让给打字；
// - 放大镜开着时，Ctrl+Alt + 方向键 / D / F / I / Enter 是它的。
// 修饰键恰好是 Ctrl+Alt 的才让；加了 Shift 的换屏、用户改成别的修饰键的照常。
namespace KittyTools.Core;

/// <summary>
/// 一个动作：名字、默认键（没有是 0）、启动器别名（英文一串、中文一串，词之间空格，都带「窗口布局」）。同 mac 不拆成一个个名字：
/// 打「窗口」「放大」只算词首对上，不会十九项一起压在别的结果上面。
/// </summary>
public sealed record WindowLayoutAction(string Action, string Title, HotKeyModifiers Modifiers, uint VirtualKey, string English, string Aliases);

public static class WindowLayoutActions
{
    public const string LeftHalf = "layoutLeftHalf";
    public const string RightHalf = "layoutRightHalf";
    public const string TopHalf = "layoutTopHalf";
    public const string BottomHalf = "layoutBottomHalf";
    public const string TopLeft = "layoutTopLeft";
    public const string TopRight = "layoutTopRight";
    public const string BottomLeft = "layoutBottomLeft";
    public const string BottomRight = "layoutBottomRight";
    public const string FirstThird = "layoutFirstThird";
    public const string CenterThird = "layoutCenterThird";
    public const string LastThird = "layoutLastThird";
    public const string FirstTwoThirds = "layoutFirstTwoThirds";
    public const string LastTwoThirds = "layoutLastTwoThirds";
    public const string Maximize = "layoutMaximize";
    public const string AlmostMaximize = "layoutAlmostMaximize";
    public const string Center = "layoutCenter";
    public const string Restore = "layoutRestore";
    public const string PreviousDisplay = "layoutPreviousDisplay";
    public const string NextDisplay = "layoutNextDisplay";

    private const HotKeyModifiers CtrlAlt = HotKeyModifiers.Control | HotKeyModifiers.Alt;

    /// <summary>十九个，按显示的先后。</summary>
    public static readonly IReadOnlyList<WindowLayoutAction> All = new WindowLayoutAction[]
    {
        Make(LeftHalf, "左半屏", CtrlAlt, HotKeyRules.VkLeft, "Left Half Window Snap Tile", "左半", "左边", "左屏", "分屏"),
        Make(RightHalf, "右半屏", CtrlAlt, HotKeyRules.VkRight, "Right Half Window Snap Tile", "右半", "右边", "右屏", "分屏"),
        Make(TopHalf, "上半屏", CtrlAlt, HotKeyRules.VkUp, "Top Half Window Snap", "上半", "上边", "分屏"),
        Make(BottomHalf, "下半屏", CtrlAlt, HotKeyRules.VkDown, "Bottom Half Window Snap", "下半", "下边", "分屏"),
        Make(TopLeft, "左上四分之一", CtrlAlt, 'U', "Top Left Quarter Corner Window", "左上", "左上角", "分屏"),
        Make(TopRight, "右上四分之一", CtrlAlt, 'I', "Top Right Quarter Corner Window", "右上", "右上角", "分屏"),
        Make(BottomLeft, "左下四分之一", CtrlAlt, 'J', "Bottom Left Quarter Corner Window", "左下", "左下角", "分屏"),
        Make(BottomRight, "右下四分之一", CtrlAlt, 'K', "Bottom Right Quarter Corner Window", "右下", "右下角", "分屏"),
        Make(FirstThird, "左三分之一", CtrlAlt, 'D', "First Left Third Window", "三分之一", "分屏"),
        Make(CenterThird, "中间三分之一", CtrlAlt, 'F', "Center Middle Third Window", "三分之一", "分屏"),
        Make(LastThird, "右三分之一", CtrlAlt, 'G', "Last Right Third Window", "三分之一", "分屏"),
        Make(FirstTwoThirds, "左三分之二", CtrlAlt, 'E', "First Left Two Thirds Window", "三分之二", "分屏"),
        Make(LastTwoThirds, "右三分之二", CtrlAlt, 'T', "Last Right Two Thirds Window", "三分之二", "分屏"),
        Make(Maximize, "最大化", CtrlAlt, HotKeyRules.VkReturn, "Maximize Window Fill Zoom", "铺满", "放大", "全屏"),
        Make(AlmostMaximize, "几乎最大化", HotKeyModifiers.None, 0, "Almost Maximize Window", "接近最大化", "最大化"),
        Make(Center, "居中", CtrlAlt, 'C', "Center Window Middle", "中间"),
        Make(Restore, "还原窗口", CtrlAlt, HotKeyRules.VkBack, "Restore Window Undo Layout", "还原", "恢复", "撤销"),
        Make(PreviousDisplay, "移到上一块屏幕", CtrlAlt | HotKeyModifiers.Shift, HotKeyRules.VkLeft, "Previous Display Screen Monitor Move Window",
            "上一块屏幕", "上一个显示器", "换屏"),
        Make(NextDisplay, "移到下一块屏幕", CtrlAlt | HotKeyModifiers.Shift, HotKeyRules.VkRight, "Next Display Screen Monitor Move Window",
            "下一块屏幕", "下一个显示器", "换屏"),
    };

    /// <summary>动作名（ActionSections、主界面不列的那些用）。</summary>
    public static readonly IReadOnlyList<string> Ids = All.Select(item => item.Action).ToArray();

    private static WindowLayoutAction Make(string action, string title, HotKeyModifiers modifiers, uint key, string english, params string[] aliases)
        => new(action, title, modifiers, key, english, string.Join(' ', aliases.Append("窗口").Append("窗口布局")));

    public static bool Contains(string action) => Ids.Contains(action);

    public static WindowLayoutAction? Find(string action) => All.FirstOrDefault(item => item.Action == action);

    /// <summary>
    /// 修饰键恰好是 Ctrl+Alt：放大镜开着、或者这个键在装着的键盘布局上用 AltGr 打得出字时让给它们、不注册（mac yieldsToVoiceOver：旁白开着时让出恰好是
    /// ⌃⌥ 的那些）。
    /// </summary>
    public static bool YieldsCtrlAlt(HotKeyModifiers modifiers) => modifiers == CtrlAlt;

    /// <summary>
    /// 常见的别的摆窗口工具（exe 名，不带 .exe）：同一个组合只有先启动的那个拿得到，用低级钩子的两边都会响。界面上不写名字（同 mac 规矩）。
    /// AquaSnap、DisplayFusion、MaxTo、WindowGrid、Divvy、WinSplit、Sizer、WindowManager、Actual Window Manager、komorebi、GlazeWM。
    /// PowerToys 的 FancyZones、RectangleWin 不算：它们的键都带 Win，和这一套撞不上，提醒了用户也找不到可关的。
    /// </summary>
    public static readonly IReadOnlySet<string> OtherManagers = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "AquaSnap.Daemon", "AquaSnap", "DisplayFusion", "MaxTo", "MaxTo.Core", "WindowGrid", "Divvy", "WinSplit", "Sizer", "WindowManager",
        "ActualWindowManagerCenter", "ActualWindowManagerCenter64", "komorebi", "glazewm",
    };

    /// <summary>这些进程名（不带 .exe）里有没有别的摆窗口工具（纯的，单测）。</summary>
    public static bool OtherManagerRunning(IEnumerable<string> processes) => processes.Any(OtherManagers.Contains);
}
