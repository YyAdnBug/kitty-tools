// 录屏 / 长截图选区边框的四条边、虚线怎么分段、发光多亮（纯函数，配单测）：照 mac 的 ScrollBorderView，线画在选区外面、不进画面；
// 只画在选区所在的那块屏里。外面放不下的那一侧（贴着屏幕边）：默认不画，整屏录制四条都是空的（mac「整屏不画」）；
// insideAtEdges 时收进选区里面画（录屏用：线设了不进截图 / 录屏，录最大化的窗口、整屏时也看得出在录哪，
// 2026-10-29 用户反馈「还是没有边框」）。坐标都是物理像素。
namespace KittyTools.Core;

public static class RecordingFrameRules
{
    /// <summary>线宽 2（mac lineWidth 2 pt），按屏幕缩放换成物理像素。</summary>
    public const double ThicknessDip = 2;

    /// <summary>蚂蚁线（倒数、自动滚动）：画 8 空 6，0.5 秒走一轮（mac Style.Beat.march）。</summary>
    public const double MarchOn = 8;
    public const double MarchOff = 6;
    public const double MarchSeconds = 0.5;

    /// <summary>暂停：画 6 空 4，不走。</summary>
    public const double PausedOn = 6;
    public const double PausedOff = 4;

    /// <summary>发光（mac shadowRadius 6）画到选区外多远（mac 窗口每边留的 14）；最亮的时候不透明度 0.6。</summary>
    public const double GlowRadius = 6;
    public const double GlowReach = 14;
    public const double GlowPeak = 0.6;

    public readonly record struct Strip(int X, int Y, int Width, int Height)
    {
        public bool IsEmpty => Width <= 0 || Height <= 0;
    }

    /// <summary>上、下、左、右四条（固定四个，用不上的是空的）；上下两条横跨两个角。</summary>
    public static Strip[] Strips(
        int left, int top, int right, int bottom,
        int screenLeft, int screenTop, int screenRight, int screenBottom,
        double scale, bool insideAtEdges = false)
    {
        var thickness = Math.Max(1, (int)Math.Round(ThicknessDip * (scale <= 0 ? 1 : scale)));
        var topIn = insideAtEdges && top - thickness < screenTop;
        var bottomIn = insideAtEdges && bottom + thickness > screenBottom;
        var leftIn = insideAtEdges && left - thickness < screenLeft;
        var rightIn = insideAtEdges && right + thickness > screenRight;

        // 每条边占的那一段：外面是 [边 − 线宽, 边)，里面是 [边, 边 + 线宽)（右、下反过来）。
        var topStart = topIn ? top : top - thickness;
        var topEnd = topIn ? top + thickness : top;
        var bottomStart = bottomIn ? bottom - thickness : bottom;
        var bottomEnd = bottomIn ? bottom : bottom + thickness;
        var leftStart = leftIn ? left : left - thickness;
        var leftEnd = leftIn ? left + thickness : left;
        var rightStart = rightIn ? right - thickness : right;
        var rightEnd = rightIn ? right : right + thickness;

        Strip Make(int l, int t, int r, int b)
        {
            l = Math.Max(screenLeft, l);
            t = Math.Max(screenTop, t);
            r = Math.Min(screenRight, r);
            b = Math.Min(screenBottom, b);
            return r > l && b > t ? new Strip(l, t, r - l, b - t) : default;
        }

        return new[]
        {
            Make(leftStart, topStart, rightEnd, topEnd),
            Make(leftStart, bottomStart, rightEnd, bottomEnd),
            Make(leftStart, topEnd, leftEnd, bottomStart),
            Make(rightStart, topEnd, rightEnd, bottomStart),
        };
    }

    /// <summary>
    /// 第 side 条（Strips 的顺序：上、下、左、右，画在选区外面的）上要画的几段：从这一条的左端 / 上端数起的物理像素，从小到大、不重叠。
    /// 虚线沿着整圈一直接下去（mac 的矩形路径：左下角起，往右、往上、往左、往下），拐角接得上；phase 从 0 加到 on + off 就是往前走一轮。
    /// on、off、phase 都是物理像素。
    /// </summary>
    public static IEnumerable<(int From, int To)> Dashes(
        int side, Strip strip, int left, int top, int right, int bottom, double on, double off, double phase)
    {
        var half = Math.Min(strip.Width, strip.Height) / 2.0;
        var (width, height) = (right - left + 2 * half, bottom - top + 2 * half);
        // start：这一条的左端 / 上端在那一圈（线的正中）上走到了哪；onward：往右 / 往下是不是顺着走
        var (length, start, onward) = side switch
        {
            0 => (strip.Width, width + height + right + half - strip.X, false),
            1 => (strip.Width, strip.X - left + half, true),
            2 => (strip.Height, 2 * width + height + strip.Y - top + half, true),
            _ => (strip.Height, width + bottom + half - strip.Y, false),
        };
        var period = on + off;
        var at = onward ? phase - start : start - on - phase;
        for (at -= Math.Ceiling(at / period) * period; at < length; at += period)
        {
            var (from, to) = (Math.Max(0, (int)Math.Round(at)), Math.Min(length, (int)Math.Round(at + on)));
            if (to > from)
            {
                yield return (from, to);
            }
        }
    }

    /// <summary>
    /// 发光的不透明度：暂停时没有；会呼吸的（长截图平时）在 0.25 和 0.6 之间慢慢来回（单程 1.2 秒）；别的停在中间值 0.4
    /// （录屏、走着蚂蚁线、减弱动态效果）。
    /// </summary>
    public static double Glow(bool paused, bool breathes, double seconds)
        => paused ? 0 : !breathes ? 0.4 : 0.25 + (GlowPeak - 0.25) * (1 - Math.Cos(Math.PI * seconds / ReminderGlowCurve.Breath)) / 2;
}
