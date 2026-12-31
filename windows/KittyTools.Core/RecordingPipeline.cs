// 录屏管线的纯规则（PLAN-v6 第 1 批，配单测）：码率、帧率上限、没新帧时补帧的时间点、裁剪矩形。
// 只放算术，不碰 D3D / WinRT，AOT 下没有反射。
using System.Diagnostics;

namespace KittyTools.Core;

public static class RecordingPipeline
{
    /// <summary>码率 = 像素数 × 帧率 × 0.07 bit，下限 1 Mbps、上限 20 Mbps（PLAN-v6 §1 第 1 批）。</summary>
    public const uint MaxBitrate = 20_000_000;

    public const uint MinBitrate = 1_000_000;

    /// <summary>超过 1 秒没有新帧，就把上一张纹理再写一帧。</summary>
    public const long RepeatAfter100Ns = 10_000_000;

    /// <summary>当前 QPC 时刻（100 ns），和 WGC 的 SystemRelativeTime 同一个时钟。</summary>
    public static long Now100Ns()
        => (long)(Stopwatch.GetTimestamp() * (10_000_000.0 / Stopwatch.Frequency));

    public static uint BitrateFor(int width, int height, int fps)
    {
        var pixels = (double)Math.Max(2, width) * Math.Max(2, height);
        var bitrate = pixels * Math.Max(1, fps) * 0.07;
        return (uint)Math.Clamp(bitrate, MinBitrate, MaxBitrate);
    }

    /// <summary>帧率是上限：两帧间隔不到 1/fps 的丢掉。</summary>
    public static bool ShouldAccept(long frameTime, long lastAccepted, int fps)
    {
        if (lastAccepted == long.MinValue)
        {
            return true;
        }

        return frameTime - lastAccepted >= 10_000_000L / Math.Max(1, fps);
    }

    /// <summary>
    /// 一帧写进视频的时间（REVIEW R24，2026-11-04）：用这一帧自己的抓取时间（captured，录制开始算 0，和音频同一个 QPC 钟），
    /// 往下对齐到帧率的格子；比上一帧该在的格子（nextSlot）还早时就放在 nextSlot，保证一帧比一帧晚、不叠在一起。
    /// 以前直接用 nextSlot：帧来得比帧率慢（60 fps 实际只来 57 帧）时视频时间比真实时间走得慢、越拖越晚，
    /// 音轨是准的，音画差就一路变大、补帧追上一次再从头来——R24 量到的锯齿。
    /// </summary>
    public static long FrameTime(long captured, long nextSlot, long interval)
    {
        if (interval <= 0)
        {
            return Math.Max(0, Math.Max(captured, nextSlot));
        }

        var snapped = captured <= 0 ? 0 : captured / interval * interval;
        return Math.Max(Math.Max(0, nextSlot), snapped);
    }

    /// <summary>停止收帧后，下一帧的补帧时刻（不早于 <paramref name="time"/>）。</summary>
    public static long NextRepeat(long lastTime, int fps)
        => lastTime + 10_000_000L / Math.Max(1, fps);

    /// <summary>按「宽高取偶数、至少 2」返回输出尺寸。</summary>
    public static (int Width, int Height) EvenSize(int width, int height)
        => (Math.Max(2, width & ~1), Math.Max(2, height & ~1));

    /// <summary>
    /// 抓到的一帧要不要缩放才进得了输出（PLAN-v66，mac evenSource）：只差取偶数裁掉的那一个像素就不用，左上角对左上角原样拷——
    /// 窗口的宽高常是奇数，以前每一帧都为这一个像素重新采样，字边整片发虚。
    /// </summary>
    public static bool NeedsScaling(int width, int height, int outputWidth, int outputHeight)
        => EvenSize(width, height) != (outputWidth, outputHeight);

    /// <summary>「标准」清晰度的长边上限（PLAN-v9 R5）。</summary>
    public const int StandardLongSide = 1920;

    /// <summary>
    /// 设置 › 录制「清晰度」的输出尺寸（PLAN-v9 R5）：原始 = 录的那一块原样（取偶数）；标准 = 长边封顶 1920、等比缩、取偶数
    /// （大屏、高分屏上文件小一半多，小字会糊一些）。本来就不到 1920 的两种一样。
    /// </summary>
    public static (int Width, int Height) OutputSize(int width, int height, bool standard)
    {
        var longSide = Math.Max(width, height);
        if (!standard || longSide <= StandardLongSide)
        {
            return EvenSize(width, height);
        }

        var scale = (double)StandardLongSide / longSide;
        return EvenSize((int)Math.Round(width * scale), (int)Math.Round(height * scale));
    }

    /// <summary>把全局坐标里的选区裁到显示器内，返回相对显示器左上角的矩形；裁不出来返回 null。</summary>
    public static (int Left, int Top, int Right, int Bottom)? Crop(
        int regionLeft, int regionTop, int regionRight, int regionBottom,
        int monitorLeft, int monitorTop, int monitorRight, int monitorBottom)
    {
        var left = Math.Max(regionLeft, monitorLeft);
        var top = Math.Max(regionTop, monitorTop);
        var right = Math.Min(regionRight, monitorRight);
        var bottom = Math.Min(regionBottom, monitorBottom);
        if (right - left < 2 || bottom - top < 2)
        {
            return null;
        }

        return (left - monitorLeft, top - monitorTop, right - monitorLeft, bottom - monitorTop);
    }
}
