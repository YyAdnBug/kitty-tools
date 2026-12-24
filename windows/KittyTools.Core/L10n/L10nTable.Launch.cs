// 英文表的「Launch」区（PLAN-v49：启动器、翻译跟上 mac 0.12.0）：并行开发的几块各写各的文件，主会话并的时候不撞。
// mac 已经有的句子（只搜主目录、阿里云那一批）在 L10nTable.Mac.cs，这里只写 Windows 自己的说法。
// 写法同别的区（L10nTable.cs 文件头）：一条一个 ("中文原文", "English")，复数写 {k|一个时|别的}。
namespace KittyTools.Core;

public static partial class L10nTable
{
    public static (string Key, string En)[] Launch() =>
    [
        // ---- 设置 › 启动器 ›「搜索范围」（L2）
        ("另加了 {0} 个文件夹", "{0|1 added folder|{0} added folders}"),
        ("「open」「find」和空格开头的文件搜索也搜这些文件夹和它们的子文件夹：外接盘、网络盘、没进 Windows 搜索索引的文件夹。node_modules、build 这类目录照旧不搜。盘没连接时跳过。不在索引里的要现扫（几秒封顶），文件特别多时可能列不全。名单只留在这台电脑，不跟着导出和同步。",
            "“open”, “find”, and searches that start with a space also look in these folders and their subfolders: external drives, network drives, and folders Windows Search hasn’t indexed. Folders like node_modules and build are still skipped, and so are disconnected drives. Folders that aren’t indexed are scanned on the spot (a few seconds at most), so results may be incomplete when there are a great many files. The list stays on this PC and isn’t exported or synced."),
        ("search.launcher.fileFolders", "external drive,external disk,portable drive,SSD,USB drive,network drive,NAS,D drive,custom folders,search folders,search scope,file search,find files"),
        // ---- 启动器：文件搜索最后一行
        ("打开 Windows 搜索设置", "Open Windows Search Settings"),
        ("搜的是建了索引的位置和「搜索范围」里另加的文件夹，不含 build、dist 这类目录", "Indexed locations and folders added in Search Scope, not build/dist folders"),
        ("↩ 打开搜索设置把它们加进索引；也能在 设置 › 启动器 ›「搜索范围」里另加",
            "↩ Open Search Settings to add them to the index, or add them in Settings › Launcher › Search Scope"),
        // ---- 翻译：阿里云（T1；别的句子 mac 都有）
        ("这台电脑的时间不准，校准后再试", "This PC’s clock is off. Correct it and try again."),
        // ---- 翻译历史：「全部 / 收藏」胶囊的悬停提示
        ("范围（Shift+Tab 切换）", "Scope (Shift+Tab to switch)"),
    ];
}
