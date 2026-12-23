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
        ("另一个摆窗口的工具也在运行，同样的快捷键会撞；在那边关掉或改掉这些键",
            "Another window manager is running, and shortcuts set in both will clash; turn them off or change them there"),
        ("装着的键盘布局里有用 AltGr 打字的：打得出字的那几个键让给它，快捷键页里能换一个组合",
            "One of your keyboard layouts types with AltGr: the keys that type a character are left to it. Set other shortcuts on the Shortcuts page"),
        ("启动器里打「左半」「最大化」，托盘菜单和鼠标按键里也能摆", "Type “left half” or “maximize” in the Launcher; the tray menu and mouse buttons work too"),
        ("摆的是前台程序当前的窗口，避开任务栏；「还原窗口」回到第一次摆之前的样子",
            "Moves the current window of the app in front, keeping clear of the taskbar; Restore Window puts it back the way it was before the first move"),
        ("窗口布局改写自的 Rectangle 的许可全文", "Full license of Rectangle, which Window Layout is adapted from"),
        ("摆不了这扇窗口", "Can’t move this window"),
        ("它是以管理员身份运行的，Kitty Tools 挪不动它", "It’s running as administrator, so Kitty Tools can’t move it"),
        ("放大镜开着，这个键让给它（它的导航也是 Ctrl+Alt）；关掉放大镜就回来",
            "Magnifier is on, so this key is left to it (it navigates with Ctrl+Alt too); it comes back when Magnifier is off"),
        ("装着的键盘布局里有用 AltGr 加这个键打字的，让给它；要用就换一个组合",
            "One of your keyboard layouts types a character with AltGr and this key, so it’s left alone; set another shortcut to use it"),
        ("启动器、托盘菜单和鼠标按键里也能摆", "Works from the Launcher, the tray menu and mouse buttons too"),
        ("添加后按 Ctrl+Alt+← → ↑ ↓ 摆到半屏、Ctrl+Alt+Enter 最大化；别的键在快捷键页里看和改",
            "Once added, press Ctrl+Alt+← → ↑ ↓ for halves and Ctrl+Alt+Enter to maximize; see and change the other keys on the Shortcuts page"),
        ("只在换窗口时看一眼放大镜开没开（要不要让键）；按下快捷键时才读写那一扇窗口，记着摆之前的大小好还原",
            "Only checks whether Magnifier is on when you switch windows, to leave its keys alone; it reads and moves that one window when you press a shortcut, and remembers the earlier frame for Restore Window"),
        ("移除后它的快捷键交还给系统和别的程序；改过的键留着，再添加就回来",
            "Removing it hands its shortcuts back to Windows and other apps; keys you changed are kept and come back when you add it again"),

        // ---- 窗口切换器：名字、全部插件和介绍页 ----
        ("窗口切换器", "Window Switcher"),
        ("{0} 窗口切换器", "{0} Window Switcher"),
        ("切换当前程序的窗口", "Switch Windows of Current App"),
        ("一次看所有窗口的缩略图，按住挑、松开就切过去；能换掉系统的 Alt+Tab",
            "Thumbnails of every window at once: hold to pick, release to switch; can replace the system Alt+Tab"),
        ("所有窗口的活缩略图一次排开，按最近用过的先后；快按一下回上一扇",
            "Live thumbnails of every window at once, most recently used first; a quick press goes back to the previous window"),
        ("在上面就能关掉、最小化、退出程序，打字搜标题和程序名；启动器里也搜得到开着的窗口",
            "Close or minimize windows and quit apps right there, or type to search titles and app names; the Launcher finds open windows too"),
        ("缩略图、程序图标、标题列表三种样式，几块屏、几个桌面的都能列",
            "Three styles: thumbnails, app icons, or a list of titles; windows on every display and desktop can be listed"),
        ("按住 Alt 连按 `（数字 1 左边那颗）挑一扇，松开就切过去；键能改，也能换掉系统的 Alt+Tab",
            "Hold Alt and keep pressing ` (the key left of 1) to pick a window, then release to switch; you can change the keys or replace the system Alt+Tab"),
        ("记着窗口用过的先后；切换器开着时才接管键盘，打开了「换掉系统的 Alt+Tab」才一直看着这一对键",
            "Remembers the order you used windows in; takes over the keyboard only while the switcher is open, and keeps watching for Alt+Tab only when “Replace the system Alt+Tab” is on"),
        ("移除后它的快捷键不再响应，Alt+Tab 还给系统；设置留着，再添加就回来",
            "Once removed, its shortcuts stop working and Alt+Tab goes back to the system; settings stay for when you add it again"),

        // ---- 窗口切换器：面板 ----
        ("搜索窗口和程序", "Search windows and apps"),
        ("最大化或还原", "Maximize or Restore"),
        ("按 W 关闭窗口，M 最小化，F 最大化或还原", "Press W to close the window, M to minimize, F to maximize or restore"),

        // ---- 窗口切换器：设置 ----
        ("换掉系统的 Alt+Tab", "Replace the system Alt+Tab"),
        ("Alt+Tab 也打开这个切换器；退出 Kitty Tools 时还给系统", "Alt+Tab opens this switcher too; given back to the system when Kitty Tools quits"),
        ("前台是以管理员身份运行的程序、或者正在玩全屏游戏时，Alt+Tab 还是系统的。",
            "While the app in front is running as administrator, or you’re playing a full-screen game, Alt+Tab is still the system one."),
        ("按住修饰键连按，挑一扇窗口，松开就切过去。W 关掉、M 最小化、Q 关掉这个程序的全部窗口、H 最小化或还原它们、F 最大化、1–9 直接切到第几张、/ 搜索，Esc 不切。",
            "Hold the modifier and keep pressing to pick a window, then release to switch. W closes, M minimizes, Q closes all of the app’s windows, H minimizes or restores them, F maximizes, 1–9 jumps to that window, / searches, Esc cancels."),
        ("程序图标", "App Icons"),
        ("一排大图标，标题写在最下面", "A row of large icons, with the title at the bottom"),
        ("一行一扇，标题看得最全", "One window per row, with the most room for titles"),
        ("同一个程序合成一格", "One Cell per App"),
        ("按 ↓ 在它的窗口里挑", "Press ↓ to pick among its windows"),
        ("系统设置里设成主显示器的那块", "The one set as the main display in Windows Settings"),
        ("按 Enter 或点一张才切过去", "Press Enter or click a window to switch"),
        ("按程序分组", "Grouped by App"),
        ("同一个程序的窗口挨在一起", "Windows of the same app stay together"),
        ("最小化的", "Minimized"),
        ("排在最后面", "At the end"),
        ("不列这些程序", "Exclude These Apps"),
        ("没有不列的程序", "No excluded apps"),
        // 设置搜索另外认的英文词（别的行用 mac 那几条，SettingsIndex.SearchIds）
        ("search.windowSwitcher.hotKeys", "Window Switcher,Switch Windows,All Windows,Task Switcher,Alt Tab,Thumbnails"),
        ("search.windowSwitcher.altTab", "Alt Tab,Alt+Tab,Replace,Switcher,Take Over,Task Switcher"),
        ("search.windowSwitcher.spaces", "Desktops,Virtual Desktops,Task View"),
        ("search.windowSwitcher.tucked", "Minimized,Hidden"),

        // ---- 窗口切换器：快捷键速查表 ----
        ("按住修饰键连按往后挑，加按 Shift 往前；松开就切到选中的那扇（按一下马上松开 = 切回上一扇；设置里能改成松开后保持开着）",
            "Hold the modifier and keep pressing to move forward, add Shift to go back; release to switch to the selected window (a quick press switches back to the previous window; settings can keep it open after you release)"),
        ("切到选中的那扇（鼠标按键打开的没有要松开的键，用它）", "Switch to the selected window (use this when opened by a mouse button, with no key to release)"),
        ("关掉选中窗口那个程序的全部窗口", "Close all windows of the selected window’s app"),
        ("最小化选中窗口那个程序的全部窗口，再按一下还原", "Minimize all windows of the selected window’s app; press again to restore them"),
        ("切过去并最大化，已经最大化的还原", "Switch to it and maximize it; restore it if it’s already maximized"),
        ("打字搜索窗口和程序（中文可以打拼音），Enter 切过去，Esc 清掉搜索",
            "Type to search windows and apps (Chinese names match pinyin), Enter switches, Esc clears the search"),
        ("图标样式里同一个程序合成一格时：在它的窗口里挑", "With one cell per app in the App Icons style: pick among that app’s windows"),
        ("滚轮上下翻排；悬停缩略图时角上能关闭、最小化、最大化，中键点一下也能关掉",
            "Scroll to move between rows; hover a thumbnail to close, minimize or maximize from its corner, or middle-click it to close"),
    ];
}
