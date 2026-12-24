// 角落缩略图（ScreenshotCard，mac ShotShelf）的几样纯函数，配单测 ShelfCardRulesTests：
// - 卡片多大（mac FlyCard.landingRect）；
// - 读屏里卡片的名字（mac ShelfCard.accessibilityName：截图「截图缩略图」、GIF「GIF 动图」、录屏 / 录音「录屏，1 分 5 秒」）；
// - 时长念法（mac ScreenRecorder.spoken：各段各自走单复数，段间空格）；
// - 关闭、到点、被挤走往右滑出的缓动（mac CAMediaTimingFunction .easeIn = 三次贝塞尔 (0.42, 0) (1, 1)）。

namespace KittyTools.Core;

public static class ShelfCardRules
{
    private const double MaxWidth = 200;
    private const double MaxHeight = 140;

    /// <summary>录音卡：波形图那么大（mac AudioRecorder.posterSize），和从哪儿飞过来没关系。</summary>
    public static readonly (double Width, double Height) AudioSize = (200, 125);

    /// <summary>
    /// 卡片的大小（DIP）：按选区（不是按图）缩进 200 × 140，小的不放大。图比选区长的（长截图）卡片还是选区那个比例，只露开头一截。
    /// </summary>
    public static (double Width, double Height) Size(double width, double height)
    {
        if (width <= 0 || height <= 0)
        {
            return AudioSize;
        }

        var fit = Math.Min(1, Math.Min(MaxWidth / width, MaxHeight / height));
        return (Whole(width * fit), Whole(height * fit));

        static double Whole(double side) => Math.Max(1, Math.Round(side, MidpointRounding.AwayFromZero));
    }

    public static string AccessibilityName(ShotKind kind, int? seconds) => kind switch
    {
        ShotKind.Gif => T("GIF 动图"),
        ShotKind.Video or ShotKind.Audio => seconds is { } length
            ? ShotHistoryRules.Title(kind) + SelectionAnnouncement.Comma + Spoken(length)
            : ShotHistoryRules.Title(kind),
        _ => T("截图缩略图"),
    };

    /// <summary>「1 小时 2 分 5 秒」「3 分 0 秒」「8 秒」：有小时才写小时，有小时或分才写分，秒一直写。</summary>
    public static string Spoken(int seconds)
    {
        seconds = Math.Max(0, seconds);
        var (hours, minutes, rest) = (seconds / 3600, seconds / 60 % 60, seconds % 60);
        var parts = new List<string>(3);
        if (hours > 0)
        {
            parts.Add(L10n.Id("duration.hours", "{0} 小时", hours));
        }

        if (hours > 0 || minutes > 0)
        {
            parts.Add(L10n.Id("duration.minutes", "{0} 分", minutes));
        }

        parts.Add(L10n.Id("duration.seconds", "{0} 秒", rest));
        return string.Join(" ", parts);
    }

    /// <summary>easeIn（0.42, 0, 1, 1）：进度 p（0–1，时间）→ 走了多少（0–1）。先按 x 二分出参数 t，再取 y。</summary>
    public static double EaseIn(double p)
    {
        p = Math.Clamp(p, 0, 1);
        double low = 0, high = 1, t = p;
        for (var step = 0; step < 30; step++)
        {
            t = (low + high) / 2;
            var x = 3 * (1 - t) * (1 - t) * t * 0.42 + 3 * (1 - t) * t * t + t * t * t;
            if (x < p)
            {
                low = t;
            }
            else
            {
                high = t;
            }
        }

        return 3 * t * t - 2 * t * t * t;
    }
}
