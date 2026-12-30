// 刘海岛的设置：文件暂存两项（PLAN-v57 R321 / R322，mac Prefs.islandShelf / islandShelfItems）。用在 Shell/ShelfStore.cs、ShelfCatcher.cs、NoticeShelf.cs。
namespace KittyTools.Infrastructure;

internal sealed partial class Settings
{
    /// <summary>文件暂存（mac islandShelf，默认开，跟着导出和同步）：拖着文件靠近屏幕顶部正中，胶囊鼓成一格，松手先放在那里。</summary>
    public bool IslandShelf { get; set; } = true;

    /// <summary>
    /// 刘海岛（插件，PLAN-v61）。形态（Core IslandRules.Shapes：notch 刘海 / capsule 胶囊）和「空闲时也显示」只有 Windows 有这样的开关，
    /// 只在 Windows 之间同步；别的键照 mac：点刘海打开（islandNotchClicks）、列出最近的提示（islandShowsHistory）、
    /// 快捷动作的先后和关掉的（islandActionOrder / islandActionsOff，一行一个动作名）。
    /// </summary>
    public string IslandShape { get; set; } = Core.IslandRules.Notch;

    public bool IslandAlwaysShown { get; set; } = true;

    public bool IslandNotchClicks { get; set; } = true;

    public bool IslandShowsHistory { get; set; }

    public string IslandActionOrder { get; set; } = string.Empty;

    public string IslandActionsOff { get; set; } = string.Empty;

    /// <summary>
    /// 架子上的文件在哪（mac islandShelfItems，新的在前）：这台电脑自己的，不导出、不同步（同 ClotheslinePegged）；空了存 null。
    /// 是路径，不进日志。
    /// </summary>
    public List<string>? IslandShelfItems { get; set; }
}
