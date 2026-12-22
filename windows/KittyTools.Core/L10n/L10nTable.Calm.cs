// 英文：主界面分主次、常用、托盘图标、第一次打开、插件介绍页（PLAN-v54）。叠在 mac 的表上面：键和 mac 一样、英文说的是 mac 东西（刘海、菜单栏）的
// 不会在这里——那几句中文本来就换成了 Windows 的说法，是新的键。
namespace KittyTools.Core;

public static partial class L10nTable
{
    internal static (string Key, string En)[] Calm() =>
    [
        // 设置 › 通用 › 托盘
        ("托盘", "Tray"),
        ("托盘图标", "Tray icon"),
        ("任务栏图标", "Taskbar icon"),
        ("灰色剪影，跟着任务栏深浅变色", "A gray silhouette that follows a light or dark taskbar"),
        ("常用是主界面最上面的一排，最多 5 个，托盘的右键菜单里也是它们。拖动、Alt + 上下箭头或右键调整先后，点图钉放进来或移出去。开关关掉的只是主界面上不显示，快捷键、托盘菜单和启动器里照旧有。",
            "Pinned items are the top row of Home, up to 5; the tray’s right-click menu shows the same ones. Drag, press Alt + Up / Down, or right-click to reorder, and click the pin to add or remove one. Turning a switch off only hides the item from Home; its shortcut, the tray menu, and the Launcher still have it."),

        // 第一次打开（mac 的英文说的是 Return；Windows 说「程序」）
        ("就是这样。以后选一条按回车，就粘贴到正在打字的地方", "That’s it. Pick an item and press Enter to paste it"),
        ("就是这样，在任何程序里都能按", "That’s it. It works in any app"),

        // 插件介绍页（mac 的英文说的是 macOS、Mac）
        ("用到时系统会问", "Windows asks when it’s needed"),
        ("合上盖子睡下去时关掉蓝牙，放进包里不会被蓝牙鼠标、键盘弄醒",
            "Turns Bluetooth off when you close the lid, so Bluetooth mice and keyboards can’t wake your PC in a bag"),

        // 右键菜单不写键位了，这个键只在速查表里说
        ("粘贴为纯文本：网页、文稿里的格式也不转成 Markdown", "Paste as plain text: formatting from web pages and documents isn’t turned into Markdown either"),
    ];
}
