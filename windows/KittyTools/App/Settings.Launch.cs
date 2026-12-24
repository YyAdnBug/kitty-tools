// 启动器、翻译两块新加的设置（PLAN-v49）。键名照 mac Storage/Prefs.swift。
namespace KittyTools.Infrastructure;

internal sealed partial class Settings
{
    /// <summary>
    /// 启动器「搜索范围」里另加的文件夹（mac launcherFileFolders，issue #107）：绝对路径、加的先后（写法 Core FileScope.Normalize）；没加过是 null。
    /// 跟着这台电脑的盘走，不进导出、不进同步。改的时候整张换掉：文件搜索在线程池里读它。
    /// </summary>
    public List<string>? LauncherFileFolders { get; set; }
}
