// 英文表的「WindowTools」区（PLAN-v55）：窗口布局、窗口切换器两个插件和启动器里搜开着的窗口。写法同别的区（L10nTable.Notes.cs 开头那几条）；
// mac 表里已经有、英文也合适的（「左半屏」「切换窗口」「已最小化」……）不再写，这里是 Windows 自己的说法：
// Ctrl+Alt 换掉 ⌃⌥、「程序」换掉「App」、放大镜和 AltGr 换掉旁白、Alt+Tab 换掉 ⌘Tab。
namespace KittyTools.Core;

public static partial class L10nTable
{
    public static (string Key, string En)[] WindowTools() =>
    [
        // ---- 窗口布局 ----
        ("按快捷键把前台程序当前的窗口摆到半屏、四分之一、三分之一或三分之二，最大化、居中，或挪到上一块 / 下一块屏；摆的时候避开任务栏。「还原窗口」回到第一次摆之前的样子。以管理员身份运行的窗口挪不动。放大镜开着时，只带 Ctrl+Alt 的键让给放大镜（它的导航也用 Ctrl+Alt）。",
            "Press a shortcut to move the current window of the app in front to a half, a quarter, a third or two thirds of the screen, maximize or center it, or send it to the previous or next display, keeping clear of the taskbar. Restore Window puts it back the way it was before the first move. Windows running as administrator can’t be moved. While Magnifier is on, keys with only Ctrl+Alt are left to it (it navigates with Ctrl+Alt too)."),
        ("放大镜开着：只带 Ctrl+Alt 的键让给放大镜，带 Shift 的照常", "Magnifier is on: keys with only Ctrl+Alt are left to it; ones with Shift still work"),
        ("当前的键盘布局用 AltGr 打字：打得出字的那几个键让给它，快捷键页里能换一个组合",
            "Your keyboard layout types with AltGr: the keys that type a character are left to it. Set other shortcuts on the Shortcuts page"),
        ("启动器里打「左半」「最大化」，托盘菜单和鼠标按键里也能摆", "Type “left half” or “maximize” in the Launcher; the tray menu and mouse buttons work too"),
        ("摆的是前台程序当前的窗口，避开任务栏；「还原窗口」回到第一次摆之前的样子",
            "Moves the current window of the app in front, keeping clear of the taskbar; Restore Window puts it back the way it was before the first move"),
        ("窗口布局改写自的 Rectangle 的许可全文", "Full license of Rectangle, which Window Layout is adapted from"),
        ("摆不了这扇窗口", "Can’t move this window"),
        ("它是以管理员身份运行的，Kitty Tools 挪不动它", "It’s running as administrator, so Kitty Tools can’t move it"),
        ("放大镜开着，这个键让给它（它的导航也是 Ctrl+Alt）；关掉放大镜就回来",
            "Magnifier is on, so this key is left to it (it navigates with Ctrl+Alt too); it comes back when Magnifier is off"),
        ("当前的键盘布局用 AltGr 加这个键打字，让给它；要用就换一个组合",
            "Your keyboard layout types a character with AltGr and this key, so it’s left alone; set another shortcut to use it"),
        ("启动器、托盘菜单和鼠标按键里也能摆", "Works from the Launcher, the tray menu and mouse buttons too"),
        ("添加后按 Ctrl+Alt+← → ↑ ↓ 摆到半屏、Ctrl+Alt+Enter 最大化；别的键在快捷键页里看和改",
            "Once added, press Ctrl+Alt+← → ↑ ↓ for halves and Ctrl+Alt+Enter to maximize; see and change the other keys on the Shortcuts page"),
        ("只在换窗口时看一眼放大镜开没开（要不要让键）；按下快捷键时才读写那一扇窗口，记着摆之前的大小好还原",
            "Only checks whether Magnifier is on when you switch windows, to leave its keys alone; it reads and moves that one window when you press a shortcut, and remembers the earlier frame for Restore Window"),
        ("移除后它的快捷键交还给系统和别的程序；改过的键留着，再添加就回来",
            "Removing it hands its shortcuts back to Windows and other apps; keys you changed are kept and come back when you add it again"),
    ];
}
