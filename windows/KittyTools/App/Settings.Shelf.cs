// 顶部胶囊「文件暂存」的两项设置（PLAN-v57 R321 / R322，mac Prefs.islandShelf / islandShelfItems）。用在 Shell/ShelfStore.cs、ShelfCatcher.cs、NoticeShelf.cs。
namespace KittyTools.Infrastructure;

internal sealed partial class Settings
{
    /// <summary>文件暂存（mac islandShelf，默认开，跟着导出和同步）：拖着文件靠近屏幕顶部正中，胶囊鼓成一格，松手先放在那里。</summary>
    public bool IslandShelf { get; set; } = true;

    /// <summary>
    /// 架子上的文件在哪（mac islandShelfItems，新的在前）：这台电脑自己的，不导出、不同步（同 ClotheslinePegged）；空了存 null。
    /// 是路径，不进日志。
    /// </summary>
    public List<string>? IslandShelfItems { get; set; }
}
