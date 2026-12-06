// 钉图上的一下滚轮拿来做什么（PLAN-v29 S6，照 mac 8ce1d977 PinPanel.scrollUse，换成 Windows 的手势；§5 第 1 条）：
// 按住 Alt 是调透明度（一格 120 = 10%，夹 10%–100%）——Ctrl + 滚轮在 Windows 上就是缩放、触控板捏合到程序这里也是它；
// 认得出是触控板（PointerDeviceType.Touchpad）、又没按 Ctrl 的两指滑不缩放（系统里它是滚动，缩放交给捏合）；
// 别的（鼠标滚轮、捏合）缩放 1.1 的 delta/120 次方（捏合的小增量按比例，以前每个事件固定 1.1）。纯函数，配单测。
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

    /// <summary>Alt + 一格滚轮调多少透明度。</summary>
    public const double OpacityStep = 0.1;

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
            : (PinWheelUse.Zoom, Math.Pow(1.1, (double)delta / Notch));
    }

    /// <summary>调过的透明度：夹在 10%–100%，取整到 1%（滑块和右键菜单里写的数对得上）。</summary>
    public static double Opacity(double current, double change)
        => Math.Round(Math.Clamp(current + change, 0.1, 1), 2);
}
