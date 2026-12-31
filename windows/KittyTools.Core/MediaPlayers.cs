// 放歌的是哪个程序（PLAN-v67，纯函数，配单测 MediaPlayersTests）：系统的媒体会话只给一个应用编号（SourceAppUserModelId），跳动条要听它出声的进程、
// 播放卡片要切到它、没封面时要画它的图标，都得先找到它的程序。打包的应用编号里带「!」，按进程自己的编号认（App 的 Shell/NowPlayingApp.cs）；
// 桌面程序的编号多半就是 exe 名，有的是自己起的，按下面的规矩猜文件名。
namespace KittyTools.Core;

public static class MediaPlayers
{
    /// <summary>一个程序最多听几个根进程（开着两份浏览器这种）。</summary>
    public const int MaxRoots = 4;

    /// <summary>编号就是商店应用（打包的程序）的。</summary>
    public static bool IsPackaged(string appUserModelId) => appUserModelId.Contains('!', StringComparison.Ordinal);

    /// <summary>桌面程序的 exe 名（小写，带 .exe）；打包的、空的是 null。猜不准时给出来的名字找不到进程，就当认不出。</summary>
    public static string? ExeName(string? appUserModelId)
    {
        var id = appUserModelId?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(id) || IsPackaged(id))
        {
            return null;
        }

        if (IslandLyrics.MozillaId().IsMatch(id))
        {
            // Mozilla 一家的编号是安装位置算出来的
            return "firefox.exe";
        }

        id = id[(id.LastIndexOfAny(new[] { '\\', '/' }) + 1)..];
        if (id.EndsWith(".exe", StringComparison.Ordinal))
        {
            return id;
        }

        // 装成应用的网页：chrome._crx_…；Opera 按频道起名：operastable
        var web = id.IndexOf("._crx_", StringComparison.Ordinal);
        var name = web > 0 ? id[..web] : MediaRules.AppLabel(id);
        return name is null ? null : name.StartsWith("opera", StringComparison.Ordinal) ? "opera.exe" : name + ".exe";
    }

    /// <summary>这个程序最上面的那几个进程（父进程不是它自己的）：出声的常是它的子进程，听的时候按进程树听。</summary>
    public static List<uint> Roots(IReadOnlyDictionary<uint, (uint Parent, string Name)> processes, Func<uint, string, bool> isPlayer)
    {
        var mine = processes.Where(item => isPlayer(item.Key, item.Value.Name)).Select(item => item.Key).ToHashSet();
        return mine.Where(pid => !mine.Contains(processes[pid].Parent)).Order().Take(MaxRoots).ToList();
    }
}
