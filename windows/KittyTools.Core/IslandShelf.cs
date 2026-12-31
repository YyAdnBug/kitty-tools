// 顶部胶囊的文件暂存：架子的规矩（纯函数，配单测；mac Shell/IslandShelf.swift、Island+Shelf.swift 里不碰界面的那一半，规格 g-island-notes G1–G6）。
// 只记文件在哪、不拷文件：新放的在前，同一个只留一份，最多 30 个。拖放、画面、存法在 App 那边（Shell/ShelfCatcher.cs、NoticeShelf.cs、ShelfStore.cs）。
namespace KittyTools.Core;

/// <summary>放下的效果（位和 OLE 的 DROPEFFECT 一样）。</summary>
[Flags]
public enum ShelfDrop
{
    None = 0,
    Copy = 1,
    Move = 2,
    Link = 4,
}

/// <summary>架子上的一个文件核下来在不在。</summary>
public enum ShelfPresence
{
    /// <summary>在（没权限看的也算在）。</summary>
    Here,

    /// <summary>所在的盘没接上、网络断了：画淡、留着。</summary>
    Away,

    /// <summary>系统明说没有，那块盘又在：从架子上拿掉。</summary>
    Gone,
}

public static class IslandShelf
{
    // ponytail: 最多 30 个，再放挤掉最旧的；那一排一次露 5 个，多的横着滚。真要放成百上千个得换成能翻页、能搜的列表
    public const int Limit = 30;

    /// <summary>「附近」：工作区顶边正中 200 × 25 的一块（胶囊平时待的地方），两边各放宽 32、往下 24（DIP）。</summary>
    public const double ZoneWidth = 200;

    public const double ZoneHeight = 25;

    public const double ZoneSide = 32;

    public const double ZoneBelow = 24;

    /// <summary>
    /// 认文件用的路径：去掉 . 和 ..、8.3 短名换成长名（有「~」时 GetFullPath 会去盘上问一下）、不带末尾的分隔符（盘根留着）。
    /// 路径是别的程序给的：不是完整路径、解不出来的给 null，不收。
    /// </summary>
    public static string? Key(string? path)
    {
        if (string.IsNullOrEmpty(path) || path.Contains('\0') || !Path.IsPathFullyQualified(path))
        {
            return null;
        }

        try
        {
            return Path.TrimEndingDirectorySeparator(Path.GetFullPath(path));
        }
        catch (Exception ex) when (ex is ArgumentException or IOException or NotSupportedException or System.Security.SecurityException)
        {
            return null;
        }
    }

    /// <summary>放进来之后的架子：新的一批排最前、照拖进来的先后，已经在架子上的挪到最前，同一个只留一份（不分大小写），最多 limit 个。</summary>
    public static List<string> Adding(IEnumerable<string> added, IEnumerable<string> items, int limit = Limit)
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        return added.Concat(items).Where(seen.Add).Take(limit).ToList();
    }

    /// <summary>临时目录里的：别的程序（和本 App 的晾衣绳、角落卡片）临时给的一次性副本，过一会儿自己就没了，不收。两边都先过 Key。</summary>
    public static bool IsTemporary(string path, string temporary)
        => path.StartsWith(Path.TrimEndingDirectorySeparator(temporary) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

    /// <summary>「附近」的中心那一块（物理像素；mac 没有刘海的屏上是菜单栏正中的一块，Windows 换成工作区顶边正中）。</summary>
    public static PixelRect Zone(WorkArea work, double scale)
    {
        var width = MonitorLayout.Pixels(ZoneWidth, scale);
        return new PixelRect(work.Left + (work.Width - width) / 2, work.Top, width, MonitorLayout.Pixels(ZoneHeight, scale));
    }

    /// <summary>「附近」整块：两边放宽 32、往下 24。往上就是屏幕顶边（任务栏在顶上时是任务栏）。</summary>
    public static PixelRect Near(PixelRect zone, double scale)
    {
        var side = MonitorLayout.Pixels(ZoneSide, scale);
        return new PixelRect(zone.X - side, zone.Y, zone.Width + side * 2, zone.Height + MonitorLayout.Pixels(ZoneBelow, scale));
    }

    public static bool Contains(PixelRect rect, int x, int y) => x >= rect.X && x < rect.Right && y >= rect.Y && y < rect.Bottom;

    /// <summary>
    /// 接的时候说哪种效果：只记位置，先说「快捷方式」，对方不给就说「复制」，都不给就不收。绝不说「移动」：
    /// 资源管理器收到移动会把原件删掉。
    /// </summary>
    public static ShelfDrop Effect(ShelfDrop allowed)
        => allowed.HasFlag(ShelfDrop.Link) ? ShelfDrop.Link : allowed.HasFlag(ShelfDrop.Copy) ? ShelfDrop.Copy : ShelfDrop.None;

    /// <summary>拖出去之后还留不留在架子上：没放成留着；按住 Ctrl（复制）或 Alt（快捷方式）放下留着；别的（挪走、放进别的程序）拿掉。</summary>
    public static bool Keeps(ShelfDrop result, bool held) => result == ShelfDrop.None || held;

    /// <summary>
    /// 胶囊这会儿让不让那一格顶上来：框选、录制倒数、状态屏、全屏藏着时（suppressed）不；正露在别的屏上时（elsewhere）不；那一排开着就接；
    /// 带按钮的提示、挂着的提醒、别的活动的卡片不顶（顶掉了按钮就没了），等它走了再拖过来；只是告诉一声的提示照样顶掉。
    /// </summary>
    public static bool Takes(bool suppressed, bool shelfOpen, bool actions, bool pinned, bool card, bool elsewhere)
        => !suppressed && !elsewhere && (shelfOpen || !(actions || pinned || card));

    /// <summary>核一个文件在不在（要碰盘：放后台调，卡住的网络盘可能几十秒才回）。</summary>
    public static ShelfPresence Check(string path)
    {
        try
        {
            File.GetAttributes(path);
            return ShelfPresence.Here;
        }
        catch (Exception ex)
        {
            return Judge(ex, ex is FileNotFoundException or DirectoryNotFoundException && Directory.Exists(Path.GetPathRoot(path)));
        }
    }

    /// <summary>
    /// 同 Check，先认是不是放进来时的那块盘（PLAN-v67，mac plugins-A5）：盘符换给了另一块 U 盘时，上面的东西是没接上，不是没了。
    /// remembered：放进来时记下的序列号（没记的是 null，照旧只看文件）；current：现在这个盘符上那块盘的（没有盘是 null）。
    /// </summary>
    public static ShelfPresence Check(string path, uint? remembered, Func<string, uint?> current)
        => remembered is { } serial && Path.GetPathRoot(path) is { Length: > 0 } root && current(root) != serial ? ShelfPresence.Away : Check(path);

    /// <summary>
    /// 看不成的时候怎么算：系统明说没有、那块盘又在 = 没了；明说没有但盘不在，或者别的读写错误（没插卡、网络断了、超时）= 没接上；
    /// 没权限看 = 在（一次没给权限，架子上的东西不能无声没了）。
    /// </summary>
    public static ShelfPresence Judge(Exception error, bool rootExists) => error switch
    {
        FileNotFoundException or DirectoryNotFoundException => rootExists ? ShelfPresence.Gone : ShelfPresence.Away,
        IOException => ShelfPresence.Away,
        _ => ShelfPresence.Here,
    };
}
