// 设置：鼠标按键、平滑滚动和保持唤醒这一版新加的（PLAN-v56，键名照 mac Storage/Prefs.swift）。同一族原来的在 Settings.cs。
namespace KittyTools.Infrastructure;

internal sealed partial class Settings
{
    /// <summary>
    /// 鼠标按键（设置 › 快捷键「鼠标按键」，mac Prefs.mouseButtonBindings）：一行一颗，写法在 Core 的 MouseButtonBindings，空 = 一颗都没设。跟着这台电脑的
    /// 鼠标，不同步（同 mac localKeys）；导出时写成 mouseButtonWinBindings（发的组合、动作和 mac 对不上，各认各的）。
    /// </summary>
    public string MouseButtonBindings { get; set; } = string.Empty;

    // 平滑滚动（插件）：这几项都和 mac 同步、互认。

    /// <summary>快速拨时滚得更远（默认开）；关掉 = 有的鼠标拨快了把几格并成一下，也只滚一格。</summary>
    public bool SmoothScrollAccelerates { get; set; } = true;

    /// <summary>左右滚动也平滑（默认开）；关掉 = 横着的滚轮、按住 Shift 拨的照系统原样，反向照旧。</summary>
    public bool SmoothScrollHorizontal { get; set; } = true;

    /// <summary>按住 Alt 拨滚轮时（mac 的 ⌥）：raw（默认，临时不平滑）/ fast / slow；认不出的当 raw。</summary>
    public string SmoothScrollOptionAction { get; set; } = "raw";

    /// <summary>按住 Win 拨滚轮时（mac 的 ⌃：Windows 上 Ctrl 加滚轮归程序缩放）：同上。</summary>
    public string SmoothScrollControlAction { get; set; } = "raw";

    /// <summary>滚动模式（PLAN-v74）：classic（默认）/ soft，认不出的当 classic；平滑程度 0 时不起作用。</summary>
    public string SmoothScrollMode { get; set; } = "classic";

    /// <summary>按住 Ctrl 拨滚轮时平滑缩放（PLAN-v74，mac 是 ⌘；默认关 = 一整格交给程序）。</summary>
    public bool SmoothScrollCommandZooms { get; set; }

    // 保持唤醒（插件）的「自动停」：三项都和 mac 同步、互认。

    /// <summary>锁屏后停（0.8.0 起默认关，mac 27f3a799；只在「屏幕也不熄」开着时起作用）。以前默认开、没动过的升级时变成关（Version 6）。</summary>
    public bool KeepAwakeStopOnLock { get; set; }

    /// <summary>没接电源、电量低于 KeepAwakeBatteryThreshold 或开着节能模式时停（默认开；没有电池的电脑不看）。</summary>
    public bool KeepAwakeStopOnLowBattery { get; set; } = true;

    /// <summary>电量低于百分之几算低（10 / 20 / 30 / 50，默认 20；别的按 20）。</summary>
    public int KeepAwakeBatteryThreshold { get; set; } = 20;
}
