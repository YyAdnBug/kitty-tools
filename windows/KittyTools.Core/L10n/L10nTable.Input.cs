// 英文表的「Input」区（PLAN-v56，输入块：鼠标按键、平滑滚动的新几行、保持唤醒自动停、睡眠关蓝牙）：并行开发的几块各写各的文件，合并时不撞。
// 译文照 mac 0.12.0 的 Localizable.xcstrings，⌥ / ⌃ / ⌘ 换成 Alt / Win / Ctrl、App 换成程序、Mac 换成电脑；mac 表里原样能用的不重写。
// 写法同别的区（L10nTable.cs 文件头）：一条一个 ("中文原文", "English")，复数写 {k|一个时|别的}。
namespace KittyTools.Core;

public static partial class L10nTable
{
    public static (string Key, string En)[] Input() =>
    [
        // ---- 鼠标按键（设置 › 快捷键「鼠标按键」）
        ("给中键、侧键设一个动作，按一下就做，键盘快捷键照样能用；也能发一个快捷键给前台的应用（比如 Ctrl+W 关掉标签页），或者做系统动作。系统自己占着的组合（比如 Win+D）录不到，用菜单里「系统」那几个。设了的键在所有应用里都归 Kitty；要在某个应用里保持原样，把它加进下面的「在这些应用里停用」。左右键不能设。以管理员身份运行的应用在前台时不响应：系统不让普通程序碰它的输入。",
            "Give the middle and side buttons an action: one press does it, and keyboard shortcuts keep working. A button can also send a shortcut to the app in front (such as Ctrl+W to close a tab) or do a system action. Shortcuts the system keeps for itself (such as Win+D) can’t be recorded; use the ones under “System” in the menu. A button you set belongs to Kitty in every app; to keep its usual behavior in an app, add the app to “Turn Off in These Apps” below. The left and right buttons can’t be set. Buttons don’t respond while an app running as administrator is in front: Windows doesn’t let ordinary apps touch its input."),
        ("中键原来在浏览器里开新标签、在一些应用里按住平移；要保留的应用加进下面的「在这些应用里停用」",
            "The middle button normally opens links in new tabs in browsers and pans in some apps; add apps that should keep it to “Turn Off in These Apps” below"),
        ("指针放在这扇窗口里，按一下要加的鼠标键（可以同时按住 Ctrl、Alt、Shift、Win）",
            "With the pointer in this window, press the mouse button to add (you can hold Ctrl, Alt, Shift, and Win too)"),
        ("接不住鼠标键：系统没让装上鼠标钩子。退出 Kitty Tools 再打开试试。",
            "Can’t catch mouse buttons: the system didn’t allow the mouse hook. Quit Kitty Tools and open it again."),
        ("名单里的应用在前台时，上面的快捷键不响应，按键交给那个应用；鼠标按键看指针下面那扇窗口是不是它。也可以在那个应用里打开托盘菜单，从菜单里停用。",
            "While an app on this list is in front, the shortcuts above don’t respond and keys go to that app; mouse buttons go by whether the window under the pointer is that app’s. You can also open the tray menu while in that app and turn them off from there."),
        ("打开系统的截图工具", "Open Snipping Tool"),
        ("切换全屏（F11）", "Toggle Full Screen (F11)"),
        ("任务视图", "Task View"),
        ("显示桌面", "Show Desktop"),
        ("切换到左边的桌面", "Switch to the Desktop on the Left"),
        ("切换到右边的桌面", "Switch to the Desktop on the Right"),
        // 平滑滚动页上指过去的那一行
        ("给中键、侧键设个动作，按一下就做", "Give the middle and side buttons an action: one press does it"),

        // ---- 平滑滚动
        ("平滑只管鼠标的滚轮，一格一格的和高分辨率的都算；精确式触控板本来就滑着滚，照系统的。按住修饰键时做什么在「修饰键」里。滑着的时候点一下鼠标就停下。",
            "Smoothing only affects mouse wheels, both notched and high-resolution; precision touchpads already scroll smoothly and work the way the system does. What holding a modifier key does is under “Modifier Keys”. Click the mouse to stop a glide."),
        ("有的鼠标拨快了一下发好几格，照着滚；关掉后一下只滚一格",
            "Some mice send several notches at once when you spin fast, and all of them count; turn off to scroll one notch at a time"),
        ("横着的滚轮、按住 Shift 拨的；关掉后左右照系统原样，反向照旧",
            "The horizontal wheel and scrolling with Shift held; turn off to scroll sideways the way the system does, still reversed if set"),
        ("按住修饰键拨滚轮时：Shift 照样平滑，左右滚由程序自己做（浏览器、Office、资源管理器都认）；Ctrl 交给程序（缩放这类）。这两个不能改。",
            "When you scroll with a modifier held: Shift still glides, and the app does the sideways scrolling (browsers, Office, and File Explorer all support it); Ctrl lets the app handle it (zooming and the like). These two can’t be changed."),
        ("按住 Alt 时", "While Holding Alt"),
        ("按住 Win 时", "While Holding Win"),
        ("鼠标指针顶在屏幕的某条边上时拨滚轮，一格调一档亮度或音量，往前拨是调高。几块屏时只认外沿，两块屏相接的那一段照常滚。只管一格一格的鼠标滚轮：按着 Ctrl、Alt、Shift、Win 时、在下面停用的程序里照常滚。音量出系统的音量浮窗；亮度调指针下那块屏（笔记本自己的屏，或在显示器菜单里打开了 DDC/CI 的外接屏），调完在底部提示上写百分比。",
            "With the pointer against an edge of the screen, each wheel notch changes brightness or volume by one step; rolling forward turns it up. With several screens, only the outer edges count; where two screens meet, the wheel scrolls as usual. Only notched mouse wheels: with Ctrl, Alt, Shift, or Win held, or in the apps excluded below, the wheel scrolls as usual. Volume shows the system volume flyout; brightness changes the screen under the pointer (a laptop’s own screen, or an external display with DDC/CI turned on in its menu) and shows the percentage in a notice at the bottom."),
        ("指针在列表里的程序上时不平滑，上面的反向照旧。常见的虚拟机、远程桌面、远程控制和全屏的游戏、放映自动不平滑，不用放进来；别的游戏、自己管滚轮的程序放进来。以管理员身份运行的程序在前台时照系统原样（也不反向）：系统不让普通程序碰它们的输入。",
            "While the pointer is over an app in this list, scrolling isn’t smoothed, but the reversing above still applies. Common virtual machines, remote desktop and remote control apps, full-screen games, and presentations aren’t smoothed automatically; add other games and apps that manage the wheel themselves. When an app running as administrator is in front, the wheel works the way the system does (no reversing either): Windows doesn’t let ordinary apps touch its input."),
        ("普通鼠标的滚轮像触控板那样滑着滚；滑多久、一格滚多远都能调，按住 Alt 或 Win 能滚快、滚慢",
            "An ordinary mouse wheel glides like a touchpad; adjust how long it glides and how far each notch goes, and hold Alt or Win to scroll faster or slower"),
        ("在游戏、虚拟机、远程桌面这类自己管滚轮的程序里自动不平滑（反向照旧），也能自己加",
            "Automatically stops smoothing in apps that handle the wheel themselves, like games, virtual machines, and Remote Desktop (reversing still applies), and you can add your own"),
        // 英文搜索词：mac 那一串说的是 Option / Control
        ("search.smoothScroll.optionKey", "Modifier,Alt,Fast scrolling,Precise scrolling,Slow"),
        ("search.smoothScroll.controlKey", "Modifier,Win,Windows key,Fast scrolling,Precise scrolling,Slow"),
    ];
}
