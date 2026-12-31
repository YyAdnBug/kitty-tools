// 录屏压缩的规则（PLAN-v6 第 3 批，配单测）：目标不超过原文件的 60%，码率按 45% 重编；输出「原名 压缩版.mp4」。
namespace KittyTools.Core;

public static class CompressionRules
{
    public const double TargetRatio = 0.6;

    public const double BitrateRatio = 0.45;

    public static bool IsSmallEnough(long originalBytes, long compressedBytes)
        => compressedBytes > 0 && compressedBytes <= originalBytes * TargetRatio;

    /// <summary>压缩版的后缀：存下来的名字，永远不翻（mac compressedSuffix）。</summary>
    public const string Suffix = " 压缩版";

    /// <summary>存成什么名字：原文件旁边，已有同名就加序号「 2」「 3」（mac compressedTarget；以前第三次压会盖掉第二次的）。</summary>
    public static string OutputPath(string source)
    {
        var directory = Path.GetDirectoryName(source) ?? ".";
        var name = Path.GetFileNameWithoutExtension(source);
        var path = Path.Combine(directory, name + Suffix + ".mp4");
        for (var index = 2; File.Exists(path); index++)
        {
            path = Path.Combine(directory, $"{name}{Suffix} {index}.mp4");
        }

        return path;
    }

    /// <summary>压缩出来的那段（名字里带「 压缩版」，这个后缀不翻）：不再压（同 mac VideoJob.available，第四轮体检 U1）。</summary>
    public static bool IsCompressed(string? path)
        => path is { Length: > 0 } && Path.GetFileNameWithoutExtension(path).Contains(Suffix, StringComparison.Ordinal);
}
