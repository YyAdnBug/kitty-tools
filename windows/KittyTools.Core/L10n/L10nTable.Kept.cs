// mac 0.10.6 之后删掉或改了说法、Windows 还在用的那几句的英文（PLAN-v47 重新从 mac 0.12.0 导表时留下的）。
// 哪一句在 Windows 上也不用了，就从这里删掉；一条都不剩时把文件和 Parts 里那一行一起删。
namespace KittyTools.Core;

public static partial class L10nTable
{
    public static (string Key, string En)[] Kept() =>
    [
        ("主界面里的格子", "Items on Home"),
        ("从边缘打开的便签多大", "How big a note opened from the edge is"),
        ("先收到还没正式发布的版本", "Get new versions before their official release"),
        ("删除所选的一条", "Delete Selected"),
        ("删除所选的提醒", "Delete Selected Reminder"),
        ("删除所选的服务", "Delete Selected Service"),
        ("删除所选的状态", "Delete Selected Status"),
        ("只在勾了的日子、这一段时间里提醒。锁屏、睡眠，或者 5 分钟没碰键盘鼠标，算休息过了，回来重新数。", "Only reminds you on the checked days, within this time range. Locking the screen, sleeping, or 5 minutes without touching the keyboard or mouse counts as a break, and the count starts over when you’re back."),
        ("在 GitHub 上新建一个问题（预填环境信息）", "Open a new issue on GitHub with your system info filled in"),
        ("怎么用", "How to Use It"),
        ("按一下试试", "Give It a Try"),
        ("插件 · 用得上再勾，以后也能在 设置 › 插件 里添加", "Plugins · optional; you can add them later in Settings › Plugins"),
        ("改按键", "Change keys"),
        ("普通鼠标的滚轮像触控板那样滑着滚；滑多久、一格滚多远都能调", "An ordinary mouse wheel glides like a touchpad; adjust how long it glides and how far each notch goes"),
        ("等着下一条提醒；一条都没有时什么都不跑", "Waits for the next reminder; nothing runs when there are none"),
        ("能做什么", "What It Does"),
        ("藏了 {0} 格", "{0} hidden"),
        ("越往右，拨一格滑得越久", "Further right, each notch glides longer"),
        ("还没有：点下面的「+」加一个名字", "None yet. Click “+” below to add a name"),
    ];
}
