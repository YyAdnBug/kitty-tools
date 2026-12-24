// 设置里归日志窗口的（PLAN-v58）：窗口的位置和大小是这台电脑自己的，同设置窗（SettingsWindowBounds）——不进导出、不同步。
namespace KittyTools.Infrastructure;

internal sealed partial class Settings
{
    /// <summary>日志窗口上次的位置和大小（物理像素 x、y、宽、高）；没记过居中（mac setFrameAutosaveName「LogWindow」）。</summary>
    public List<int>? LogWindowBounds { get; set; }
}
