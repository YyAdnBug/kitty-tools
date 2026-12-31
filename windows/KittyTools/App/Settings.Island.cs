// 刘海岛的设置里 PLAN-v67 加的几项（键照 mac 0.12.1）。用在 Shell/NoticeEcho.cs、NoticeAudio.cs、NoticeLyrics.cs、NowPlayingHost.cs、ShelfStore.cs。
namespace KittyTools.Infrastructure;

internal sealed partial class Settings
{
    /// <summary>
    /// 显示在哪块屏（mac islandDisplay；Core IslandRules.DisplayPlaces：main 主显示器 / all 所有显示器）。Windows 没有带刘海的屏，没有 mac 的 notched。
    /// 跟着这台电脑接的屏幕走：不同步，照常导出（同 mac）。
    /// </summary>
    public string IslandDisplay { get; set; } = Core.IslandRules.MainDisplay;

    /// <summary>跳动条跟着声音跳（mac islandLiveBars，默认开）：不同步，照常导出（同 mac）。</summary>
    public bool IslandLiveBars { get; set; } = true;

    /// <summary>
    /// 正在播放的歌词（mac islandLyrics；Core IslandLyrics.Places：off 不显示 / card 在卡片里 / always 在刘海下面）：默认不显示——
    /// 打开以后歌名、艺人、专辑、时长会发给 lrclib.net。跟着导出和同步；导入把它打开时先说一声（ImportReview）。
    /// </summary>
    public string IslandLyrics { get; set; } = Core.IslandLyrics.Off;

    /// <summary>
    /// 架子上的文件放进来时在哪块盘（路径 → 卷序列号，mac islandShelfVolumes）：插着的是另一块同名的 U 盘时当没接上。这台电脑自己的，
    /// 不导出、不同步；是路径，不进日志。
    /// </summary>
    public Dictionary<string, uint>? IslandShelfVolumes { get; set; }
}
