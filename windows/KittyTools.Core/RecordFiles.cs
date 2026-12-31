// 录屏、录音的文件（PLAN-v66 第二轮，复查 1、3、4、10）：录着的时候叫什么、存好以后叫什么、上次没存完的这次怎么办。都是纯规则。
// 「进行中」记的是一列：没存成的那段留在里面，马上再录一段也不会把它盖掉。
namespace KittyTools.Core;

/// <summary>上次留在「进行中」里的一段，这次启动怎么办。</summary>
public enum RecordLeftover
{
    /// <summary>临时文件还在：接着存。</summary>
    Settle,

    /// <summary>已经是正式的名字（录成 GIF 的那段录像，转到一半退出了）：就是它，说一声。</summary>
    Adopt,

    /// <summary>连文件夹都不在（移动硬盘没插、网络盘没连上）：记着，下次再看。</summary>
    Wait,

    /// <summary>文件夹在、文件没了（用户自己删了、上次其实存好了）：划掉。</summary>
    Drop,
}

public static class RecordFiles
{
    private const string TemporarySuffix = ".tmp.mp4";

    /// <summary>「进行中」最多记几段：一直没插回来的盘上的那些，挤掉最早的。</summary>
    public const int MaxPending = 20;

    /// <summary>录着时的名字：点开头，和存好的在同一个文件夹（同一个盘，存好只是改名）。</summary>
    public static string TemporaryName(Guid id) => $".{id:N}{TemporarySuffix}";

    public static bool IsTemporary(string path)
        => NameOf(path) is { Length: > 0 } name && name[0] == '.' && name.EndsWith(TemporarySuffix, StringComparison.OrdinalIgnoreCase);

    /// <summary>转存到一半的名字：跟着临时文件走，上次转到一半退出留下的，这次接着存之前认得出、删得掉。</summary>
    public static string Staging(string temporary)
        => (IsTemporary(temporary) ? temporary[..^TemporarySuffix.Length] : temporary) + ".remux.mp4";

    /// <summary>重名的接着编号：「录屏 ….mp4」「录屏 … (2).mp4」。</summary>
    public static string Unique(string path, Func<string, bool> taken)
    {
        if (!taken(path))
        {
            return path;
        }

        var extension = Path.GetExtension(path);
        var stem = path[..^extension.Length];
        for (var index = 2; ; index++)
        {
            var candidate = $"{stem} ({index}){extension}";
            if (!taken(candidate))
            {
                return candidate;
            }
        }
    }

    public static RecordLeftover Next(string path, bool fileExists, bool folderExists)
        => fileExists ? IsTemporary(path) ? RecordLeftover.Settle : RecordLeftover.Adopt
            : folderExists ? RecordLeftover.Drop : RecordLeftover.Wait;

    /// <summary>「进行中」加一段（已经有了不重复加）；满了挤掉最早的。</summary>
    public static List<string> Add(IEnumerable<string>? pending, string path)
    {
        var list = (pending ?? []).Where(item => !Same(item, path)).Append(path).ToList();
        return list.Count <= MaxPending ? list : list[^MaxPending..];
    }

    public static List<string> Remove(IEnumerable<string>? pending, string path)
        => (pending ?? []).Where(item => !Same(item, path)).ToList();

    private static bool Same(string left, string right) => string.Equals(left, right, StringComparison.OrdinalIgnoreCase);

    /// <summary>两种分隔符都认：单测在哪种系统上跑都一样。</summary>
    private static string NameOf(string path) => path[(path.LastIndexOfAny(['\\', '/']) + 1)..];
}
