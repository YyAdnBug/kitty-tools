// 启动器、翻译两块新加的设置（PLAN-v49）。键名照 mac Storage/Prefs.swift。
namespace KittyTools.Infrastructure;

internal sealed partial class Settings
{
    /// <summary>
    /// 启动器「搜索范围」里另加的文件夹（mac launcherFileFolders，issue #107）：绝对路径、加的先后（写法 Core FileScope.Normalize）；没加过是 null。
    /// 跟着这台电脑的盘走，不进导出、不进同步。改的时候整张换掉：文件搜索在线程池里读它。
    /// </summary>
    public List<string>? LauncherFileFolders { get; set; }

    // PLAN-v69（mac 0.12.1），键名、默认值照 mac，跟着导出、和 mac 同步

    /// <summary>路径模式列文件夹时带不带隐藏的项（mac launcherPathHidden，默认带）：面包屑行尾的眼睛、Ctrl+Shift+. 拨，不在设置页里。</summary>
    public bool LauncherPathHidden { get; set; } = true;

    /// <summary>右键「识别二维码」（mac finderMenuScanCode，默认不显示）。</summary>
    public bool FinderMenuScanCode { get; set; }

    /// <summary>右键「选中时也能新建文件」（mac finderMenuNewBeside）。</summary>
    public bool FinderMenuNewBeside { get; set; } = true;

    /// <summary>右键里自己的脚本（mac finderMenuScripts）。</summary>
    public bool FinderMenuScripts { get; set; } = true;

    // mac 按住 ⌥ 右键换出来的两项，Windows 做成单独的两项（默认不显示）；mac 没有这两个键，只在 Windows 之间同步
    public bool FinderMenuCopyShellPath { get; set; }

    public bool FinderMenuCopyStem { get; set; }
}
