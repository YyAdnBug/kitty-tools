// 钉图上的一下滚轮拿来做什么（PLAN-v29 S6，照 mac 8ce1d977 PinPanel.scrollUse，换成 Windows 的手势；§5 第 1 条）：
// 按住 Alt 是调透明度（一格 120 = 10%，夹 10%–100%）——Ctrl + 滚轮在 Windows 上就是缩放、触控板捏合到程序这里也是它；
// 认得出是触控板（PointerDeviceType.Touchpad）、又没按 Ctrl 的两指滑不缩放（系统里它是滚动，缩放交给捏合）；
// 别的（鼠标滚轮、捏合）缩放 e 的 0.08 × delta/120 次方（PLAN-v42 对齐 mac：一格滚轮 = 一行 8 点 → ×1.083，原来 1.1；捏合的小增量按比例）。
// Alt 一格 5%（mac 一行 5%，原来 10%），小增量照加、不取整（复查 B6）。纯函数，配单测。
namespace KittyTools.Core;

public enum PinWheelUse
{
    None,
    Zoom,
    Opacity,
}

public static class PinWheel
{
    /// <summary>一格滚轮（WHEEL_DELTA）。</summary>
    public const int Notch = 120;

    /// <summary>Alt + 一格滚轮调多少透明度（mac 一行 5%）。</summary>
    public const double OpacityStep = 0.05;

    /// <summary>一格滚轮缩放的对数（mac 一行 8 点 × 0.01）。</summary>
    public const double ZoomPerNotch = 0.08;

    /// <summary>
    /// Value：缩放时是乘的倍数，调透明度时是加多少（往上滚变实）。
    /// ponytail: 认不出触控板（驱动报成鼠标）时两指滑照旧缩放；真机 HANDTEST 2306 报回来再换认法。
    /// </summary>
    public static (PinWheelUse Use, double Value) Use(int delta, bool alt, bool control, bool touchpad)
    {
        if (delta == 0)
        {
            return (PinWheelUse.None, 0);
        }

        if (alt)
        {
            return (PinWheelUse.Opacity, OpacityStep * delta / Notch);
        }

        return touchpad && !control
            ? (PinWheelUse.None, 0)
            : (PinWheelUse.Zoom, Math.Exp(ZoomPerNotch * delta / Notch));
    }

    /// <summary>
    /// 调过的透明度：夹在 10%–100%，不取整（复查 B6，照 mac changeOpacity：触控板的小增量一下不到 1%，取整就整个吞掉了）；
    /// HUD、滑块、右键菜单里显示时再取整。
    /// </summary>
    public static double Opacity(double current, double change)
        => Math.Clamp(current + change, 0.1, 1);
}
