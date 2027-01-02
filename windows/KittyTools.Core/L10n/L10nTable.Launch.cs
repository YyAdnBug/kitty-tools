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

        // ---- PLAN-v69（mac 0.12.1）。启动器：路径模式的眼睛；书签读不到
        ("不列隐藏的项目（Ctrl+Shift+.）", "Hide hidden items (Ctrl+Shift+.)"),
        ("列出隐藏的项目（Ctrl+Shift+.）", "Show hidden items (Ctrl+Shift+.)"),
        ("返回「{0}」（Ctrl+↑）", "Back to “{0}” (Ctrl+↑)"),
        ("它的数据正被浏览器占着：关掉浏览器，或者过一会儿再打开启动器", "The browser is using its data. Quit the browser, or open the Launcher again later"),
        // ---- 脚本：起不来的原因；右键一次选的分两批到
        ("批处理（.cmd、.bat）不能在网络路径里跑：先把那个共享映射成一个盘符，或者把脚本写成 .ps1",
            "Batch files (.cmd, .bat) can’t run in a network path. Map that share to a drive letter first, or write the script as .ps1"),
        ("交给它的文字太长了，一次放不下", "The text you’re passing to it is too long to fit"),
        ("选的太多，一次交不过去：分几次选", "Too many items to pass at once. Select fewer and run it again"),
        ("又交来的 {0} 项排在后面，跑完接着做", "{0|{0} more item is queued and will run when it finishes|{0} more items are queued and will run when it finishes}"),
        // ---- 资源管理器右键：跨盘移动没拷全
        ("{0} 项没拷全，原件还在原处", "{0|{0} item wasn’t fully copied, so the original is still there|{0} items weren’t fully copied, so the originals are still there}"),
        // ---- 设置 › 快捷键「自己加的」
        ("在启动器里选中应用、命令、网页搜索这些，按 Ctrl+K 选「设置快捷键…」，就会列在这里。",
            "In the Launcher, select an app, command, or web search, press Ctrl+K, and choose “Set Shortcut…”. It will be listed here."),
        ("这台电脑上找不到它了，按了没反应，可以清掉", "No longer on this PC, so it does nothing. You can clear it."),
        // ---- 资源管理器右键：新的几项（mac 说的是访达、替身、刘海岛，这里另写）
        ("在旁边新建文本文件", "New Text File Next to It"),
        ("新建文本文件到这个文件夹", "New Text File in This Folder"),
        ("选中一个文件夹时建在它里面，选中别的建在旁边；建的和空白处的「新建文本文件」一样。",
            "With one folder selected, the file goes inside it; otherwise it goes next to what you selected. Same file as “New Text File” on empty space."),
        ("只在选中的是图片时出现：把二维码、条码的内容拷进剪贴板，是网址的在顶部提示上能点开。",
            "Shown only when images are selected: copies what’s in the QR codes and barcodes. If it’s a web address, you can open it from the notice."),
        ("完整路径、不加引号，选了几个就一行一个，空白处是这个文件夹的路径，快捷方式是原身的路径。拷好后顶部提示说一声，剪贴板历史里也有。",
            "Full paths without quotes, one per line; on empty space it’s this folder’s path, and for a shortcut it’s the original’s path. A notice confirms the copy, and it’s also in your clipboard history."),
        ("已拷贝快捷方式自己的路径", "Copied the shortcut’s own path"),
        ("已拷贝路径，有的是快捷方式自己的", "Copied paths; some are the shortcuts’ own"),
        ("已拷贝路径，快捷方式换成了原身的", "Copied paths, with originals for shortcuts"),
        ("有 {0} 张没能读（读不了、文件太大，或者还没从云盘下载）",
            "{0|{0} image couldn’t be read (unreadable, too large, or not downloaded from the cloud yet)|{0} images couldn’t be read (unreadable, too large, or not downloaded from the cloud yet)}"),
        // ---- 设置 › 资源管理器右键 › 自己的脚本
        ("在资源管理器里右键就能对选中的东西跑", "Right-click in File Explorer to run them on the selected items"),
        ("脚本开头加一行「# @kitty.finder」就列在资源管理器右键里、不再进启动器。后面能写什么时候出：files 选中文件时，folders 选中文件夹时，blank 在空白处，或者几个扩展名（png jpg）；不写就都出。",
            "Add a line “# @kitty.finder” at the top of a script to list it in File Explorer’s context menu instead of the Launcher. After it, you can say when it appears: files, folders, blank (empty space), or extensions such as png jpg. Leave it bare to always show it."),
        ("选中的东西按顺序交给脚本（PowerShell 里是 $args），在它们所在的文件夹里跑；选中一个文件夹时就在它里面跑。脚本以你的身份运行，只放信得过的。",
            "Selected items are passed to the script in order ($args in PowerShell). It runs in their folder, or inside the folder if only one is selected. Scripts run as you, so add only ones you trust."),
        ("在资源管理器里右键就有它。", "Right-click in File Explorer to find it."),
        ("列在资源管理器右键里", "List in Explorer Menu"),
        ("写了就不进启动器，改在资源管理器里右键时出现；选中的东西一个一个是参数（PowerShell 里是 $args），在它们所在的文件夹里跑。后面能写什么时候出：files、folders、blank（空白处），或者扩展名（png jpg）；要先添加「资源管理器右键」插件",
            "Lists the script in File Explorer’s right-click menu instead of the Launcher. Each selected item is one argument ($args in PowerShell), and the script runs in the folder they’re in. After it you can say when to show: files, folders, blank (empty space), or extensions (png jpg). Requires the Explorer Menu plugin"),
        ("改好保存，在资源管理器里右键试试", "Edit and save it, then try it by right-clicking in File Explorer"),
        ("新建右键脚本", "New Context Menu Script"),
        ("点一下后按新的组合；右键可清除", "Click, then press a new combination; right-click to clear it"),
        ("还没有右键用的脚本", "No context menu scripts yet"),

        // ---- PLAN-v69 §3.11 查漏那一批。出错的原因（ErrorText.For，全 App 共用；没有句号，接在标题下面）
        ("没查出原因，可以过一会儿再试", "The cause isn’t clear. Try again in a moment"),
        ("它正被别的程序占着", "Another program is using it"),
        ("找不到它了，可能删掉或者改了名", "It can’t be found. It may have been deleted or renamed"),
        ("那块盘或者网络上的文件夹连不上", "The drive or network folder can’t be reached"),
        ("路径太长了", "The path is too long"),
        ("还没从云盘下载，云盘的程序也没在运行", "It hasn’t been downloaded from the cloud, and the cloud drive app isn’t running"),
        ("没有能打开它的程序", "No app can open it"),
        ("取消了", "Canceled"),
        ("文件的内容不对，可能坏了", "The file’s contents aren’t right. It may be damaged"),
        ("内存不够了", "Not enough memory"),
        ("等太久了，没有回应", "It took too long to respond"),
        // ---- 启动器：清空回收站、看全文
        ("回收站是空的", "The Recycle Bin is empty"),
        ("已清空回收站", "Emptied the Recycle Bin"),
        ("没能清空回收站", "Couldn’t empty the Recycle Bin"),
        ("这个文件里有认不出的字节，显示出来的和真正会跑的可能不一样。", "This file has bytes that can’t be read as text, so what you see may differ from what actually runs."),
        // ---- 资源管理器右键：两项拷贝的说明、解压、撤销移动
        ("能直接粘进终端：有空格、括号这些的加上双引号，几个用空格隔开。", "Ready to paste into a terminal: paths with spaces, parentheses, and the like get double quotes, and several are separated by spaces."),
        ("去掉 .docx、.png 这类系统认得的扩展名，文件夹的名字不动；几样就一行一个。", "Drops extensions Windows recognizes, like .docx and .png. Folder names stay as they are, one name per line."),
        ("做好的那几样原件移到了回收站", "originals of the finished ones went to the Recycle Bin"),
        ("密码里有系统 tar 认不了的字，这里解不开", "The password has characters the system’s tar can’t handle, so it can’t be extracted here"),
        ("原处只剩一部分，两边都没动", "Only part of it is still in the original place, so nothing was changed"),
        ("这块盘没有回收站", "This drive has no Recycle Bin"),
        ("停了，还有 {0} 样原件没动", "{0|Stopped; {0} original left in place|Stopped; {0} originals left in place}"),
    ];
}
