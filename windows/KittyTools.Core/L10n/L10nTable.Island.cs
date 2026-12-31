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
        // ---- 间隔提醒（R325）：mac 的英文说的是 Mac
        ("只在勾了的日子、这一段时间里提醒。离开电脑满 5 分钟（锁屏、睡眠、没碰键盘鼠标都算）算休息过了，回来重新数。",
            "Only reminds you on the checked days, within this time range. Being away for 5 minutes or more (screen locked, PC asleep, or no keyboard or mouse use) counts as a break, and the count starts over when you’re back."),
        // ---- 刘海岛（插件，PLAN-v61）：mac 有的句子在 L10nTable.Mac.cs
        ("search.island.shape", "Shape,Notch,Capsule,Pill"),
        ("外形", "Shape"),
        ("刘海", "Notch"),
        ("胶囊", "Capsule"),
        ("离屏幕顶边一点，四角都圆", "Sits just below the top edge, rounded all around"),
        ("贴着屏幕顶边，内容从里面往下长", "Attached to the top edge; content grows down out of it"),
        ("一直留在屏幕顶上正中", "Stays at the top center of the screen"),
        ("关着时，有提示、挂着东西时才长出来。它会盖住最大化窗口标题栏正中的一小块；前台程序全屏时自动藏起。",
            "When off, it only grows out for notices and activities. It covers a small part of a maximized window’s title bar, and hides while an app is full screen."),
        ("在触控板上两指往下滑也行；刘海两边挂着东西时打开它的卡片，没有时是快捷动作。关掉以后，提示和挂在刘海两边的录制计时这些照常，快捷键照样能叫出快捷动作。",
            "Swiping down with two fingers on a touchpad works too. If something is showing beside the notch, its card opens; otherwise you get quick actions. When off, notices and activities still appear, and the shortcut still opens quick actions."),
        ("拖着文件靠近刘海时长出一格，松手就放进去；点刘海那一张上能打开、拖走、共享。只记位置、不拷贝文件：原文件被删或挪走，就从这里消失。拖到别处后从这里拿掉，按住 Ctrl 或 Alt 拖的留着。以管理员身份运行的程序里的文件拖不进来。",
            "Drag files near the notch and it opens a slot; let go to drop them in. Click the notch to open, drag out, or share them. Only the location is kept, not a copy: if the original is deleted or moved, it disappears from here. Files you drag elsewhere leave the shelf; hold Ctrl or Alt to keep them. Files can’t be dragged in from apps running as administrator."),
        ("几样同时有时露最要紧的（录制、提醒、正在播放），点开后再点一下、滚一下轮到下一张。",
            "When several are going, the most important shows (recording, reminder, Now Playing). Once open, click or scroll again for the next one."),
        ("音乐、播客、浏览器里的视频都认（系统音量浮层里能看到的那一个），点开能暂停、切歌、拖进度。暂停 30 秒后刘海两边收起；想接着放，点刘海再两指往下滑一次还找得到它。",
            "Works with music, podcasts, and browser videos (whatever shows in the system volume flyout); click it to pause, skip, or scrub. It tucks away after 30 seconds paused; to pick up where you left off, click the notch, then swipe down once with two fingers."),
        ("点刘海、两指往下滑或者按「打开刘海岛」的快捷键（到 设置 › 快捷键 里设）叫出来的就是这一排。刘海两边挂着东西（在放歌、在录制）时，点刘海先展开它，再点一次才是这一排。拖动调整先后。",
            "This row opens when you click the notch, swipe down with two fingers, or press the Open Notch shortcut (set it in Settings › Shortcuts). If something is showing beside the notch, such as music or a recording, the first click expands that and the next one opens this row. Drag to reorder."),
        ("屏幕顶上一块刘海：点它叫出快捷动作，录屏计时、提醒倒数、正在播放挂在两边",
            "A notch at the top of the screen: click it for quick actions, with recordings, reminder countdowns, and Now Playing beside it"),
        ("{0}，左右键选快捷动作，回车执行，Esc 关闭", "{0}. Use the left and right arrow keys to choose a quick action, Enter to run it, Esc to close"),
        ("屏幕顶上一直有一块刘海，也能换成胶囊；点它叫出截图、录屏、识字这些快捷动作",
            "Keeps a notch at the top of the screen (or a capsule). Click it for quick actions like Screenshot, Screen Recording, and Extract Text"),
        ("文件拖到刘海上先放着，点刘海拿出来打开、拖走或共享", "Drop files on the notch to keep them handy, then click it to open, drag out, or share them"),
        ("看着指针有没有停在刘海上、前台是不是全屏；开着文件暂存时看有没有拖着文件靠近，打开了正在播放才读播放信息，放歌时听那个程序的声音算跳动条的高低（不保存，能单独关掉）",
            "Watches whether the pointer is over the notch and whether an app is full screen; with the shelf on, whether files are dragged near; reads what’s playing only if Now Playing is on, and listens to that app’s sound while music plays to move the bars (nothing is saved, and you can turn this off separately)"),
        ("移除后屏幕顶上不再有刘海、两边不挂计时；提示照常弹。设置留着，再添加就回来",
            "The notch and the timers beside it go away. Notices still appear. Your settings are kept for when you add it back"),
        ("两指往上推：收起；正在放歌时左右滑切歌", "Swipe up with two fingers to close; swipe left or right to change songs while music is playing"),
        ("用快捷键打开时：选快捷动作、执行", "When opened with the shortcut: choose and run a quick action"),
        // ---- 刘海岛跟上 mac 0.12.1（PLAN-v67）：只写 Windows 换了说法的
        ("在主显示器顶上正中", "At the top center of the main display"),
        ("选所有显示器时，每块屏顶上都有一块，挂着的东西一起露着；提示照旧只出在指针所在的屏上。哪块屏上的程序全屏了，那一块先藏起来。",
            "With All Displays, every screen gets one at the top, showing the same activities. Notices still appear only on the screen with the pointer. On a screen where an app is full screen, it hides."),
        ("只听正在放歌的那个程序，算出高低就扔，不保存、不发送。", "Listens only to the app that’s playing, works out the bar heights, and throws the sound away. Nothing is saved or sent."),
        ("这台电脑的 Windows 版本听不了单个程序的声音，条摆着不动", "This version of Windows can’t listen to a single app, so the bars stay still"),
        ("没听到声音。换首歌再看", "No sound heard. Try another song"),
        ("脚本停在这里，等你在岛上点了再往下走；编号由你起，没点、关掉、到点都是空的。第一次会单独问你一次；开着全屏程序、锁着屏幕时不弹",
            "The script waits here until you click a button on the notch. You choose the IDs; the result is empty if you don’t click, close it, or time runs out. The first time, you’re asked separately. It doesn’t appear while an app is full screen or the PC is locked"),
        ("并进 %USERPROFILE%\\.claude\\settings.json：它要跑命令时，岛上把整条命令写出来，点「允许」才跑。终端里照样能选，在那边选了卡片自己收；没点、关掉、命令超过 300 个字或 6 行时只在终端里问",
            "Merge into %USERPROFILE%\\.claude\\settings.json: when it wants to run a command, the notch shows the whole command and runs it only if you click Allow. You can still answer in the terminal, and the card then closes by itself. If you don’t click, close it, or the command is over 300 characters or 6 lines, it’s only asked in the terminal"),
    ];
}
