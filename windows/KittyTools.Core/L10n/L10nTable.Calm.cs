// 英文：托盘图标、插件介绍页（PLAN-v54）。叠在 mac 的表上面：键和 mac 一样、英文说的是 mac 东西（刘海、菜单栏）的
// 不会在这里——那几句中文本来就换成了 Windows 的说法，是新的键。
namespace KittyTools.Core;

public static partial class L10nTable
{
    internal static (string Key, string En)[] Calm() =>
    [
        // 设置 › 通用 › 托盘
        ("托盘", "Tray"),
        ("托盘图标", "Tray icon"),
        ("灰色剪影，跟着任务栏深浅变色", "A gray silhouette that follows a light or dark taskbar"),

        // 插件介绍页（mac 的英文说的是 macOS、Mac）
        ("用到时系统会问", "Windows asks when it’s needed"),
        ("合上盖子睡下去时关掉蓝牙，放进包里不会被蓝牙鼠标、键盘弄醒",
            "Turns Bluetooth off when you close the lid, so Bluetooth mice and keyboards can’t wake your PC in a bag"),

        // 状态屏：拦不住了才结束的那两种（PLAN-v72，mac 说的是「辅助功能」授权）
        ("前台换成了以管理员身份运行的程序，键盘拦不住", "An app running as administrator came to the front, so the keyboard can’t be blocked"),
        ("键盘鼠标的拦截断了，没能重新装上", "Keyboard and mouse blocking stopped working and couldn’t be restarted"),

        // 右键菜单不写键位了，这个键只在速查表里说
        ("粘贴为纯文本：网页、文稿里的格式也不转成 Markdown", "Paste as plain text: formatting from web pages and documents isn’t turned into Markdown either"),
    ];
}
