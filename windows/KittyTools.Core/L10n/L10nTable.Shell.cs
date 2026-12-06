// 英文表的「Shell」区（PLAN-v37 A）：托盘菜单、底部提示的固定字、设置窗的外框（侧栏、页头、共用部件、子页页头、恢复默认）、
// 通用页主页和「功能」子页、界面语言那一行、「已更新到」。mac 表里没有的、或者 mac 的英文说的是 mac 的东西（盖过去）。
// 一条一个 ("中文原文", "English")，键和代码里 T("…") 的字一字不差；复数写 {k|一个时|别的}，日期写格式项（{0:MMM d}、{0:t}）。
// 口气照 mac（TRANSLATION.md 四）：菜单项、按钮、页名 Title Case，行名、说明句首大写；路径 Settings › General；引号 “ ”，撇号 ’。
namespace KittyTools.Core;

public static partial class L10nTable
{
    public static (string Key, string En)[] Shell() =>
    [
        // 托盘菜单
        ("停止录屏 {0}", "Stop Screen Recording {0}"),
        ("停止录音 {0}", "Stop Audio Recording {0}"),
        ("{0} · 取消", "{0} · Cancel"),
        ("恢复提醒（暂停到 {0:H:mm}）", "Resume Reminders (Paused Until {0:t})"),
        ("暂停到 {0:H:mm}", "Pause Until {0:t}"),
        ("暂停到明天 {0:H:mm}", "Pause Until Tomorrow {0:t}"),
        ("提醒暂停到 {0:H:mm}", "Reminders paused until {0:t}"),
        ("按定时保持唤醒中 · {0}", "Keep Awake on Schedule · {0}"),
        ("保持唤醒（{0}）", "Keep Awake ({0})"),
        ("保持唤醒（再按一次停止）", "Keep Awake (Press Again to Stop)"),
        ("30 分钟", "30 Minutes"),
        ("1 小时", "1 Hour"),
        ("2 小时", "2 Hours"),
        ("5 小时", "5 Hours"),

        // 底部提示
        ("{0} 提示", "{0} Notice"),
        ("{0}，{1}", "{0}, {1}"),
        ("{0}。可以{1}", "{0}. Actions: {1}"),
        ("关闭提示", "Close Notice"),
        ("在资源管理器中显示", "Show in File Explorer"),
        ("打不开", "Couldn’t open it"),
        ("旧版本的文件已清理", "Old version files were cleaned up"),

        // 设置窗外框
        ("{0} 设置", "{0} Settings"),
        ("资源管理器右键", "Explorer Menu"),
        ("便签与提醒", "Notes and Reminders"),
        ("高级", "Advanced"),
        ("返回{0}设置", "Back to {0} settings"),
        ("返回（Alt + ←）", "Back (Alt + ←)"),
        ("恢复默认（{0}）", "Restore Defaults ({0})"),
        ("应用别名、便携软件的文件夹、隐藏的应用", "App aliases, folders of portable apps, and hidden apps"),
        ("启动器里要打的词、开关和快捷键", "What you type in the Launcher, toggles, and shortcuts"),
        ("「关键词 空格 内容」直达的搜索、没有本地结果时的兜底、一键打开的网址",
            "Searches you reach with “keyword space text”, fallbacks when nothing local matches, and links you open in one go"),
        ("每天自动备份关着", "Daily backup is off"),
        ("最近一份每日备份：{0}", "Latest daily backup: {0}"),

        // 功能（Feature.Title / Blurb 里 Windows 自己的说法）
        ("一个搜索框：打开应用、文件和网页，顺手算算式", "One search box to open apps, files, and web pages, and do quick math"),
        ("单独按住 Ctrl（能换成 Alt、Shift、Win）一会儿，列出当前程序菜单里的全部快捷键",
            "Hold Ctrl on its own (or Alt, Shift, Win) to list every shortcut in the current app’s menus"),
        ("在资源管理器里右键：拷贝路径、新建文件、移动复制、压缩解压",
            "Right-click in File Explorer to copy paths, create files, move or copy, and compress or extract"),
        ("鼠标滚轮像触控板那样滑着滚，鼠标单独反向，按程序停用",
            "Smooth mouse-wheel scrolling like a touchpad, its own scroll direction, and per-app exceptions"),
        ("不让电脑睡、不让屏幕熄：手动开一段，或按时段自动开", "Keeps your PC and display awake: for a while, or on a schedule"),
        ("合上盖子睡着时关掉蓝牙，醒来再打开：放进包里不会被蓝牙键鼠弄醒",
            "Turns Bluetooth off when you close the lid and back on at wake, so Bluetooth mice and keyboards can’t wake your PC in a bag"),

        // 通用页
        ("没添加", "None added"),
        ("外观：{0}", "Appearance: {0}"),
        ("强调色：{0}", "Accent color: {0}"),
        ("石墨", "Graphite"),
        ("跟随 设置 › 个性化 › 颜色 里的强调色", "Uses the accent color in Settings › Personalization › Colors"),
        ("右键菜单和焦点框仍跟系统", "Context menus and focus rectangles still use the system color"),
        ("右键菜单、焦点框这些由系统绘制，仍使用系统强调色。", "Windows draws context menus and focus rectangles, so they keep the system accent color."),
        ("没能写入开机启动", "Couldn’t turn on start at login"),
        ("注册表 Run 项写入失败", "Couldn’t write the Run entry in the registry"),
        ("已允许", "Allowed"),
        ("打开麦克风的隐私设置", "Open microphone privacy settings"),
        ("现在不让桌面应用用麦克风", "Desktop apps aren’t allowed to use the microphone right now"),
        ("到 设置 › 隐私和安全性 › 麦克风 里打开「允许桌面应用访问你的麦克风」。",
            "In Settings › Privacy & security › Microphone, turn on “Let desktop apps access your microphone”."),
        ("从这台电脑移除 Kitty Tools…", "Remove Kitty Tools from This PC…"),
        ("删掉快捷方式、开机启动和保存的密钥", "Deletes the shortcut, start at login, and saved keys"),
        ("开始菜单快捷方式、开机启动和凭据管理器里保存的密钥会删掉；数据可以留着。",
            "The Start menu shortcut, start at login, and keys saved in Credential Manager are deleted. You can keep your data."),
        ("关掉的功能不出现在快捷键、托盘菜单和启动器里，也不在后台运行；它的数据和设置都留着，打开就回来。",
            "Features you turn off disappear from shortcuts, the tray menu, and the Launcher, and don’t run in the background. Their data and settings stay, and come back when you turn them on."),
        ("提示显示在", "Show notices at"),
        ("顶部是黑色胶囊，停上去展开", "At the top it’s a black capsule that expands on hover"),
        ("屏幕底部", "Bottom of Screen"),
        ("屏幕顶部", "Top of Screen"),
        ("提示会出现在屏幕底部", "Notices will appear at the bottom of the screen"),
        ("提示会出现在屏幕顶部", "Notices will appear at the top of the screen"),
        ("只换 Kitty Tools 自己的提示，不改系统通知。", "Only affects Kitty Tools’ own notices, not system notifications."),
        ("开着时别的程序截图、录屏、共享屏幕也拍不到提示。Kitty Tools 自己截图、录屏时一直不拍进去。",
            "When on, other apps’ screenshots, recordings, and screen sharing don’t capture notices either. Kitty Tools never captures them in its own screenshots and recordings."),
        ("顶部胶囊", "Top Capsule"),
        ("提示显示在屏幕顶部时，没有提示的空当里挂在顶上，点开是卡片",
            "When notices are at the top, these stay on the capsule between notices. Click to open a card."),
        ("录屏、录音的计时", "Screen and audio recording timer"),
        ("点开能停止、暂停", "Click to stop or pause"),
        ("几样同时有时露最要紧的（录制、提醒、正在播放），卡片上滚轮或「下一个」换着看。胶囊不进截图和录屏。",
            "When several are going, the most important shows (recording, reminder, Now Playing). Scroll or click “Next” on the card to switch. The capsule never appears in screenshots or recordings."),
        ("一小时内的提醒倒数", "Countdown to reminders within an hour"),
        ("点开能提前结束、推后 5 分钟", "Click to end early or push back 5 minutes"),
        ("只算一次性的提醒。十分钟以上只写分钟，最后十分钟按秒走。",
            "Only one-time reminders count. It shows minutes until the last ten minutes, then counts seconds."),
        ("点开能暂停、切歌、拖进度", "Click to pause, skip, or scrub"),
        ("音乐、播客、浏览器里的视频都认（系统音量浮层里能看到的那一个）。暂停 30 秒后胶囊收起。",
            "Works with music, podcasts, and browser videos (whatever shows in the system volume flyout). The capsule hides after 30 seconds paused."),
        ("封面的颜色跟着每首歌变，封面太灰时用强调色。", "Artwork color changes with each song, and uses the accent color when the artwork is too gray."),

        // SettingsSummary：行尾的状态（日期按界面语言的 Culture）
        ("{0} 分钟前", "{0|{0} minute ago|{0} minutes ago}"),
        ("{0} 小时前", "{0|{0} hour ago|{0} hours ago}"),
        ("{0:M月d日}", "{0:MMM d}"),
        ("今天 {0:HH:mm}", "Today {0:t}"),

        // 界面语言
        ("跟随系统：Windows 的首选语言里英语排在中文前面就用英文，别的都用简体中文。",
            "System Language uses English when English comes before Chinese in your Windows preferred languages, and Simplified Chinese otherwise."),
    ];
}
