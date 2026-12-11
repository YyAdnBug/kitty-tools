// 录屏在 App 里修剪首尾（PLAN-v43 R225，mac 第七轮体检 N5 fcbd7975：VideoExport.trimmedTarget、VideoTrimWindow.kept / contentSize、
// VideoJob.lengthChange）：存成什么名字、留下哪一段、预览多大、结果提示里的「0:42 → 0:15」。纯函数，配单测 TrimRulesTests（期望值照 mac）。
namespace KittyTools.Core;

public static class TrimRules
{
    /// <summary>修剪版的后缀：存下来的名字，永远不翻（同「 压缩版」，mac trimmedSuffix、拍板 D6）。</summary>
    public const string Suffix = " 修剪版";

    /// <summary>两头离开头 / 结尾不到这么多秒算没动，剩下的不到这么多秒算没留（mac 1/60 秒）。</summary>
    public const double Slack = 1.0 / 60;

    /// <summary>预览最大、最小多大（DIP，mac maxContent / minContent）。</summary>
    public const double MaxWidth = 800;

    public const double MaxHeight = 500;

    public const double MinWidth = 520;

    public const double MinHeight = 260;

    /// <summary>
    /// 修剪版存在哪：原文件旁边，原名后面加「 修剪版」、扩展名照旧；重名加序号（「… 修剪版 2.mp4」）。修剪版再剪不叠后缀；
    /// 压缩版剪出来的还带「 压缩版」；名字中间碰巧有「 修剪版」的不当成后缀。
    /// </summary>
    public static string OutputPath(string source)
    {
        var directory = Path.GetDirectoryName(source) ?? ".";
        var name = Path.GetFileNameWithoutExtension(source);
        var at = name.LastIndexOf(Suffix, StringComparison.Ordinal);
        if (at >= 0 && name[(at + Suffix.Length)..].All(c => c == ' ' || char.IsAsciiDigit(c)))
        {
            name = name[..at];
        }

        var extension = Path.GetExtension(source);
        var path = Path.Combine(directory, name + Suffix + extension);
        for (var index = 2; File.Exists(path); index++)
        {
            path = Path.Combine(directory, $"{name}{Suffix} {index}{extension}");
        }

        return path;
    }

    /// <summary>
    /// 两个滑块选完留下哪一段（秒）：夹进整段；两头都没动（离开头、结尾都不到 Slack）、或者剩下的不到 Slack 的是 null
    /// （当没剪：不导出一份一样的）。不是有限数的起点当开头、终点当结尾。
    /// </summary>
    public static (double Start, double End)? Kept(double start, double end, double duration)
    {
        if (!(duration > 0) || !double.IsFinite(duration))
        {
            return null;
        }

        var from = Math.Clamp(double.IsFinite(start) ? start : 0, 0, duration);
        var to = Math.Clamp(double.IsFinite(end) ? end : duration, from, duration);
        if (to - from < Slack || (from < Slack && duration - to < Slack))
        {
            return null;
        }

        return (from, to);
    }

    /// <summary>预览多大（DIP）：画面按比例缩进 800 × 500、不放大，再不小于 520 × 260（多出来的是黑边）。</summary>
    public static (double Width, double Height) PreviewSize(double width, double height)
    {
        if (!(width > 0) || !(height > 0))
        {
            return (MaxWidth, MaxHeight);
        }

        var fit = Math.Min(1, Math.Min(MaxWidth / width, MaxHeight / height));
        return (Math.Max(MinWidth, Math.Round(width * fit)), Math.Max(MinHeight, Math.Round(height * fit)));
    }

    /// <summary>结果提示里时长的变化「0:42 → 0:15」；原来多长不知道就只写剪完的（mac VideoJob.lengthChange）。</summary>
    public static string LengthChange(long? fromSeconds, long toSeconds)
        => fromSeconds is { } from
            ? $"{CapsuleActivities.Clock(from)} → {CapsuleActivities.Clock(toSeconds)}"
            : CapsuleActivities.Clock(toSeconds);
}
