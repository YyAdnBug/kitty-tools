// 英文表的「Island」区（PLAN-v57）：顶部胶囊的文件暂存、间隔提醒、便签里 Windows 自己的说法。
// mac 有的句子在 L10nTable.Mac.cs（导入的），这里只写 Windows 换了说法的和 mac 没有的；译文照 mac 0.12.0 Localizable.xcstrings 里那一句改。
namespace KittyTools.Core;

public static partial class L10nTable
{
    public static (string Key, string En)[] Island() =>
    [
        // ---- 文件暂存（R321、R322）
        ("放进暂存", "Add to shelf"),
        ("把文件拖到屏幕顶部正中暂存", "Drag files to the top center of the screen to keep them here"),
        ("拖着文件靠近屏幕顶部正中，先放在这里", "Drag files to the top center of the screen to keep them for later"),
        ("拖着文件靠近屏幕顶部正中时胶囊长出一格，松手就放进去；点胶囊能打开、拖走、共享。只记位置、不拷贝文件：原文件被删或挪走，就从这里消失。拖到别处后从这里拿掉，按住 Ctrl 或 Alt 拖的留着。以管理员身份运行的程序里的文件拖不进来。",
            "Drag files near the top center of the screen and the capsule opens a slot; let go to drop them in. Click the capsule to open, drag out, or share them. Only the location is kept, not a copy: if the original is deleted or moved, it disappears from here. Files you drag elsewhere leave the shelf; hold Ctrl or Alt to keep them. Files can’t be dragged in from apps running as administrator."),
        // ---- 间隔提醒（R325）：mac 的英文说的是 Mac
        ("只在勾了的日子、这一段时间里提醒。离开电脑满 5 分钟（锁屏、睡眠、没碰键盘鼠标都算）算休息过了，回来重新数。",
            "Only reminds you on the checked days, within this time range. Being away for 5 minutes or more (screen locked, PC asleep, or no keyboard or mouse use) counts as a break, and the count starts over when you’re back."),
    ];
}
