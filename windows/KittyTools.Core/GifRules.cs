// 转 GIF 的规则（第四版第 3 批；PLAN-v43 R224 照 mac VideoExport；PLAN-v76 起分小 / 中 / 大三档，中就是原来的 15 fps、宽不超过 960）：
// 高取偶数，时长上限 60 秒（超出只转前 60 秒）。纯函数，配单测（期望值照 mac VideoExportTests）。
namespace KittyTools.Core;

/// <summary>转成 GIF 的三档（mac VideoExport.GIFSize；设置 RecordGifSize 存 small / medium / large）。</summary>
public enum GifSize
{
    Small,
    Medium,
    Large,
}

public static class GifRules
{
    /// <summary>设置里存的值，先后同 GifSize。</summary>
    public static readonly string[] SizeKeys = { "small", "medium", "large" };

    /// <summary>存着的那一档；没存过、认不出来都当中。</summary>
    public static GifSize Size(string? saved) => Array.IndexOf(SizeKeys, saved) is >= 0 and var index ? (GifSize)index : GifSize.Medium;

    public static string Key(GifSize size) => SizeKeys[(int)size];

    /// <summary>宽超过这么多才按比例缩（mac GIFSize.maxWidth）。</summary>
    public static int MaxWidth(GifSize size) => size switch
    {
        GifSize.Small => 640,
        GifSize.Large => 1440,
        _ => 960,
    };

    /// <summary>每秒几帧（mac GIFSize.frameRate）。</summary>
    public static int Fps(GifSize size) => size switch
    {
        GifSize.Small => 10,
        GifSize.Large => 20,
        _ => 15,
    };

    public static string Title(GifSize size) => size switch
    {
        GifSize.Small => T("小"),
        GifSize.Large => T("大"),
        _ => T("中"),
    };

    /// <summary>设置「GIF 大小」左边那句（mac GIFSize.caption）。</summary>
    public static string Caption(GifSize size) => size switch
    {
        GifSize.Small => T("最宽 640、每秒 10 帧，文件大约是「中」的三分之一"),
        GifSize.Large => T("最宽 1440、每秒 20 帧，文件大约是「中」的三倍"),
        _ => T("最宽 960、每秒 15 帧"),
    };

    /// <summary>右键「转成 GIF ▸」里的一项：「小（最宽 640）」。</summary>
    public static string MenuTitle(GifSize size) => T("{0}（最宽 {1}）", Title(size), MaxWidth(size));

    /// <summary>
    /// 一帧停多久（1/100 秒，GIF 的延时以它记）：小 10、大 5 正好；中的 1/15 s 记成 0.07 s（同 mac；放起来比原片慢约 5%）。
    /// </summary>
    public static int FrameDelay(GifSize size) => (int)Math.Round(100.0 / Fps(size));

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

    /// <summary>输出尺寸（mac VideoExport.size）：宽超过这一档才按比例缩、高取偶数；不超过的原样。</summary>
    public static (int Width, int Height) TargetSize(int width, int height, GifSize size = GifSize.Medium)
    {
        if (width <= 0 || height <= 0)
        {
            return (1, 1);
        }

        var widest = MaxWidth(size);
        if (width <= widest)
        {
            return (width, height);
        }

        var even = Math.Max(2, (int)Math.Round(height * (double)widest / width / 2, MidpointRounding.AwayFromZero) * 2);
        return (widest, even);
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

    /// <summary>
    /// 几帧（mac VideoExport.frames 的个数）：按这一档的帧率、最多前 60 s；不到一帧的也给一帧，什么都没有是 0。
    /// 减一点点再往上取整：2.0 × 15 算成 30.000…04 时别多出一帧落在结尾上。
    /// </summary>
    public static int FrameCount(double seconds, GifSize size = GifSize.Medium)
    {
        var span = Math.Min(Math.Max(0, double.IsFinite(seconds) ? seconds : 0), MaxSeconds);
        return (int)Math.Ceiling(span * Fps(size) - 1e-6);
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
