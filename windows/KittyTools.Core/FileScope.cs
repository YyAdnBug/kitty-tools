// 启动器「搜索范围」里另加的文件夹（PLAN-v49 L2，照 mac Launcher/FileSearch.swift 的 scopes / isExcluded / isConnected，issue #107；纯函数，配单测）。
// 起点和 mac 不一样：mac 平常只搜主目录，Windows 本来就搜整个系统索引（开着 Everything 时是全部本地盘），所以另加的只补两种——
// 不在索引里的（外接盘、网络盘、没让系统索引的盘），和平常不要的系统位置里的（Program Files、ProgramData、AppData 里的某个文件夹）。
// - Scopes：真去搜的那几个——盘没接上的跳过（只比盘符，不碰盘），已经在别的里面的不重复；
// - Root：一条结果落在哪个另加的文件夹里（最深的那个），FileSearchFilter.IsExcluded 据此只滤它下面的依赖目录；加的是整块盘时不算——
//   要的是盘上自己的文件，盘根下的 Program Files 这些照原来的规矩不要。
// 路径都不分大小写、按「\」分段比；存的形式是 Normalize 过的（没有结尾的「\」，盘根留着「D:\」）。
namespace KittyTools.Core;

public static class FileScope
{
    /// <summary>存进名单的写法：斜杠统一、去掉结尾的「\」，盘根是「D:\」。</summary>
    public static string Normalize(string folder)
    {
        var path = folder.Trim().Replace('/', '\\').TrimEnd('\\');
        return path.Length == 2 && path[1] == ':' ? path + "\\" : path;
    }

    /// <summary>path 就是 folder，或在它里面。</summary>
    public static bool Contains(string folder, string path)
    {
        var root = folder.TrimEnd('\\');
        return path.StartsWith(root, StringComparison.OrdinalIgnoreCase) && (path.Length == root.Length || path[root.Length] == '\\');
    }

    /// <summary>整块盘（「D:\」）。</summary>
    public static bool IsDrive(string folder) => folder.TrimEnd('\\') is { Length: 2 } drive && drive[1] == ':';

    /// <summary>名字（列表里的第一段字）：路径最后一段；盘根就是它自己。</summary>
    public static string Name(string folder)
    {
        var name = IsDrive(folder) ? string.Empty : Path.GetFileName(folder);
        return name.Length > 0 ? name : folder;
    }

    /// <summary>
    /// 那块盘接着没有（mac isConnected）：drives 是眼下有的盘（「C:\」这种，DriveInfo.GetDrives 的 Name，只读盘符表、不碰盘）；
    /// 网络路径（\\服务器\共享）没有盘符，当它连着——连不上时由扫的那一边限时。
    /// </summary>
    public static bool IsConnected(string folder, IReadOnlyCollection<string> drives)
        => folder.Length < 2 || folder[1] != ':' || drives.Contains(folder[..2] + "\\", StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// 真去搜的那几个（mac scopes）：连着的、去重、已经在别的里面的不要（顺序照加的先后）。在别的里面、但那边平常不要它的
    /// （加了主目录又加了 AppData 里的一个文件夹）要留着：扫那个大的时候进不去它。
    /// </summary>
    public static List<string> Scopes(IEnumerable<string> folders, IReadOnlyCollection<string> drives, string systemDrive)
    {
        var connected = folders.Select(Normalize)
            .Where(folder => folder.Length > 0 && IsConnected(folder, drives))
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
        return connected.Where(folder =>
        {
            var others = connected.Where(other => other != folder).ToList();
            return !others.Any(other => Contains(other, folder)) || FileSearchFilter.IsExcluded(folder + @"\_", systemDrive, others);
        }).ToList();
    }

    /// <summary>path 落在哪个另加的文件夹里（最深的那个，不含它自己）；整块盘不算（见文件头）。没有是 null。</summary>
    public static string? Root(string path, IReadOnlyList<string> folders)
    {
        string? found = null;
        foreach (var folder in folders)
        {
            if (!IsDrive(folder) && path.Length > folder.Length && Contains(folder, path) && (found is null || folder.Length > found.Length))
            {
                found = folder;
            }
        }

        return found;
    }
}
