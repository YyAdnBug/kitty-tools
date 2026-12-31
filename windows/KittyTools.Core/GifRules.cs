// 转 GIF 的规则（第四版第 3 批；PLAN-v43 R224 照 mac VideoExport 改成 15 fps、宽不超过 960、高取偶数）：时长上限 60 秒（超出只转前 60 秒）。
// 纯函数，配单测（期望值照 mac VideoExportTests）。
namespace KittyTools.Core;

public static class GifRules
{
    /// <summary>宽超过这么多才按比例缩（mac maxWidth）。</summary>
    public const int MaxWidth = 960;

    public const int TargetFps = 15;

    /// <summary>一帧停多久（1/100 秒）：1/15 s 记成 0.07 s（GIF 的延时以 1/100 s 记，同 mac；放起来比原片慢约 5%）。</summary>
    public const int FrameDelay = 7;

    public const int MaxSeconds = 60;

    /// <summary>录成 GIF 快到上限：最后这么多秒计时变橙、后面带上「/ 1:00」。</summary>
    public const int ClosingSeconds = 10;

    /// <summary>
    /// 录制控制条的计时（PLAN-v66，mac RecordingHUD.applyClock）：平时「0:42」；录成 GIF 的最后 10 秒「0:52 / 1:00」、Closing 是 true
    /// ——到 1 分钟会自己停，原来到点一声不响。
    /// </summary>
    public static (string Text, bool Closing) Clock(long seconds, bool gif)
        => gif && seconds >= MaxSeconds - ClosingSeconds
            ? ($"{CapsuleActivities.Clock(seconds)} / {CapsuleActivities.Clock(MaxSeconds)}", true)
            : (CapsuleActivities.Clock(seconds), false);

    /// <summary>输出尺寸（mac VideoExport.size）：宽超过 960 才按比例缩到 960、高取偶数；不超过的原样。</summary>
    public static (int Width, int Height) TargetSize(int width, int height)
    {
        if (width <= 0 || height <= 0)
        {
            return (1, 1);
        }

        if (width <= MaxWidth)
        {
            return (width, height);
        }

        var even = Math.Max(2, (int)Math.Round(height * (double)MaxWidth / width / 2, MidpointRounding.AwayFromZero) * 2);
        return (MaxWidth, even);
    }

    /// <summary>存成什么名字（mac VideoExport.target / savedURL）：和视频同名换成 .gif、放在同一个文件夹，已有同名就加序号「 2」「 3」，不覆盖。</summary>
    public static string OutputPath(string source)
    {
        var directory = Path.GetDirectoryName(source) ?? ".";
        var name = Path.GetFileNameWithoutExtension(source);
        var path = Path.Combine(directory, name + ".gif");
        for (var index = 2; File.Exists(path); index++)
        {
            path = Path.Combine(directory, $"{name} {index}.gif");
        }

        return path;
    }

    /// <summary>源帧率 → 15 fps 时每隔几帧取一帧（最少 1）。</summary>
    public static int SampleStep(int sourceFps) => Math.Max(1, (int)Math.Round(sourceFps / (double)TargetFps));

    /// <summary>
    /// 几帧（mac VideoExport.frames 的个数）：每 1/15 s 一帧、最多前 60 s；不到一帧的也给一帧，什么都没有是 0。
    /// 减一点点再往上取整：2.0 × 15 算成 30.000…04 时别多出一帧落在结尾上。
    /// </summary>
    public static int FrameCount(double seconds)
    {
        var span = Math.Min(Math.Max(0, double.IsFinite(seconds) ? seconds : 0), MaxSeconds);
        return (int)Math.Ceiling(span * TargetFps - 1e-6);
    }

    /// <summary>最近邻缩放（GIF 只有 256 色，插值没有意义）。</summary>
    public static byte[] NearestScale(byte[] source, int sourceWidth, int sourceHeight, int width, int height)
    {
        var result = new byte[width * height * 4];
        for (var y = 0; y < height; y++)
        {
            var sourceY = Math.Min(sourceHeight - 1, y * sourceHeight / height);
            for (var x = 0; x < width; x++)
            {
                var sourceX = Math.Min(sourceWidth - 1, x * sourceWidth / width);
                var from = (sourceY * sourceWidth + sourceX) * 4;
                var to = (y * width + x) * 4;
                result[to] = source[from];
                result[to + 1] = source[from + 1];
                result[to + 2] = source[from + 2];
                result[to + 3] = 255;
            }
        }

        return result;
    }
}
