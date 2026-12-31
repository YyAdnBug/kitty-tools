// 同步文件夹的读写（PLAN-v5 §2.1–§2.3；REVIEW R26 从 App 挪进 Core，执行层的集成测试直接用它）：
// 只写自己的子文件夹；云盘还没下载的占位文件不读（当成没有）；单个文件超过 SyncFile.MaxBytes 不读；
// 写一律「临时文件 + 替换」。
// 同步文件夹在 OneDrive 这类云盘（按需下载）里时，别的电脑新写的文件常常只在线：KeepLocal 给同步文件夹设上「始终保留在此设备上」
// （FILE_ATTRIBUTE_PINNED，PLAN-v20 M2 = REVIEW R77，mac 调 startDownloading），云盘客户端自己把它下下来；占位与否也进指纹，
// 下载完了下一轮就会重读（大小、时间不变，只有这个属性变）。
namespace KittyTools.Core.Sync;

public sealed class SyncDisk(string root)
{
    // FILE_ATTRIBUTE_RECALL_ON_DATA_ACCESS：云盘的占位文件，一读就开始下载、会卡住。
    private const FileAttributes RecallOnDataAccess = (FileAttributes)0x400000;

    public string Root { get; } = root;

    private const FileAttributes Pinned = (FileAttributes)0x80000;
    private const FileAttributes Unpinned = (FileAttributes)0x100000;
    private const FileAttributes RecallOnOpen = (FileAttributes)0x40000;

    /// <summary>
    /// 同步文件夹是云盘的按需下载文件夹（带云文件的属性 / 是重分析点）时，设上「始终保留在此设备上」；已经设过、不是云盘的不动。
    /// 设上了返回 true。设不上（云盘客户端没在跑、不支持）给 false，由调用方记日志（Core 不写日志）。
    /// </summary>
    public static bool KeepLocal(string folder)
    {
        try
        {
            var attributes = File.GetAttributes(folder);
            if ((attributes & Pinned) != 0 && (attributes & Unpinned) == 0)
            {
                return true;
            }

            var cloud = (attributes & (Unpinned | RecallOnOpen | RecallOnDataAccess | FileAttributes.ReparsePoint)) != 0;
            if (!cloud)
            {
                return false;
            }

            File.SetAttributes(folder, (attributes & ~Unpinned) | Pinned);
            return (File.GetAttributes(folder) & Pinned) != 0;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return false;
        }
    }

    /// <summary>指纹里一个文件的样子：修改时间、大小，还没下载的（占位）多一个 p。</summary>
    public static string Stamp(FileInfo info)
        => info.Exists ? $"{info.LastWriteTimeUtc.Ticks}:{info.Length}{(IsPlaceholder(info.FullName) ? ":p" : string.Empty)}" : "-";

    public bool IsUsable => Directory.Exists(Root);

    public static bool IsPlaceholder(string path)
    {
        try
        {
            var attributes = File.GetAttributes(path);
            return (attributes & RecallOnDataAccess) != 0 || (attributes & FileAttributes.Offline) != 0;
        }
        catch
        {
            return true;
        }
    }

    public bool Exists(string relative) => File.Exists(Path.Combine(Root, relative));

    public string? ReadText(string relative)
    {
        var path = Path.Combine(Root, relative);
        try
        {
            if (!File.Exists(path) || IsPlaceholder(path) || new FileInfo(path).Length > SyncFile.MaxBytes)
            {
                return null;
            }

            return File.ReadAllText(path);
        }
        catch
        {
            return null;
        }
    }

    /// <summary>写一个文件。文件夹自己不在了（拔了盘、网络盘断了）不替用户建回来：建出来的是原路径上一个假的（mac write 的 guard isDirectory）。</summary>
    public bool WriteText(string relative, string text)
    {
        var path = Path.Combine(Root, relative);
        var temporary = path + ".tmp";
        try
        {
            if (!IsUsable)
            {
                return false;
            }

            Directory.CreateDirectory(Path.GetDirectoryName(path)!);
            File.WriteAllText(temporary, text);
            File.Move(temporary, path, overwrite: true);
            return true;
        }
        catch
        {
            return false;
        }
    }

    public string? Marker() => ReadText(SyncFolderRules.MarkerFile) is { } text
        ? SyncFolderRules.ParseMarker(text)
        : null;

    /// <summary>有哪几台电脑；列不出来当没有（要分清的用 ListDevices）。</summary>
    public List<string> DeviceIds() => ListDevices() ?? new List<string>();

    /// <summary>有哪几台电脑：还没有 devices/ 是空的；**有却列不出来是 null**——那不是「没有别的电脑」，按没有算的话共用的图全成了没人引用。</summary>
    public List<string>? ListDevices()
    {
        var folder = Path.Combine(Root, SyncFolderRules.DevicesFolder);
        try
        {
            return Directory.EnumerateDirectories(folder)
                .Select(Path.GetFileName)
                .Where(name => name is not null && SyncFolderRules.IsDeviceName(name))
                .Select(name => name!)
                .ToList();
        }
        catch (DirectoryNotFoundException)
        {
            // Directory.Exists 在没有权限、网络盘断了时也说「不在」，所以不先问它：真的没有才走到这里。整个文件夹没了的不算「没有电脑」
            return IsUsable ? new List<string>() : null;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>刚改过（离现在不到 2 秒，或者写着以后的时刻）：可能正写到一半、同一刻里还会再改，这一轮不能算读清楚了（mac NoteSyncDisk.read 的 stamp）。</summary>
    public static bool JustChanged(string path)
    {
        try
        {
            return DateTime.UtcNow - File.GetLastWriteTimeUtc(path) <= TimeSpan.FromSeconds(2);
        }
        catch
        {
            return true;
        }
    }

    /// <summary>里面有东西却连标记都没有：不是我们的文件夹，不碰。</summary>
    public bool LooksForeign()
    {
        if (Marker() is not null)
        {
            return false;
        }

        try
        {
            return Directory.Exists(Root) && Directory.EnumerateFileSystemEntries(Root).Any();
        }
        catch
        {
            return true;
        }
    }

    /// <summary>
    /// 一轮要读的那几个文件现在的样子：标记、每台的 device.json 和这几类的文件，各记路径、修改时间、大小（没有的记 -）。
    /// 和上一轮什么都没剩下时的一样，这一轮就不用整份读、整份合（REVIEW R49）。只读属性，云盘的占位文件不会因此开始下载。
    /// </summary>
    public string Fingerprint(IEnumerable<string> kinds, bool notes = false)
    {
        var builder = new System.Text.StringBuilder();
        void Add(string relative)
        {
            builder.Append(relative).Append('=').Append(Stamp(new FileInfo(Path.Combine(Root, relative)))).Append('\n');
        }

        var wanted = kinds.ToList();
        Add(SyncFolderRules.MarkerFile);
        var devices = DeviceIds().OrderBy(id => id, StringComparer.Ordinal).ToList();
        foreach (var device in devices)
        {
            Add(DevicePath(device));
            foreach (var kind in wanted)
            {
                Add(KindPath(device, kind));
            }
        }

        // 便签（PLAN-v13）：每台的 notes/、erased.json 和共用的 images/ 也算进来
        if (notes)
        {
            Notes.NoteSyncDisk.AddFingerprint(this, builder, devices);
        }

        return builder.ToString();
    }

    /// <summary>
    /// 一台电脑的子文件夹里最后一次有文件变的时刻（UTC 毫秒；mac NoteSyncDisk 的 Peer.seen）：只读属性，云盘的占位文件不会因此开始下载。
    /// 读不到、一个文件都没有是 0。
    /// </summary>
    public long LastChange(string device)
    {
        try
        {
            var folder = Path.Combine(Root, SyncFolderRules.DevicesFolder, device);
            var latest = Directory.EnumerateFiles(folder, "*", SearchOption.AllDirectories)
                .Select(path => File.GetLastWriteTimeUtc(path))
                .DefaultIfEmpty(DateTime.MinValue)
                .Max();
            return latest == DateTime.MinValue ? 0 : new DateTimeOffset(latest.Ticks, TimeSpan.Zero).ToUnixTimeMilliseconds();
        }
        catch
        {
            return 0;
        }
    }

    public static string DevicePath(string device)
        => Path.Combine(SyncFolderRules.DevicesFolder, device, SyncFolderRules.DeviceFile);

    public static string KindPath(string device, string kind)
        => Path.Combine(SyncFolderRules.DevicesFolder, device, SyncFolderRules.FileName(kind));
}
