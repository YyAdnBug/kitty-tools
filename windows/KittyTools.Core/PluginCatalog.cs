// 插件的声明（PLAN-v44 复查，照 mac Shell/Plugin.swift，纯数据配单测 PluginCatalogTests）：每个插件归插件页的哪一组、介绍页的「能做什么」
// 「怎么用」、「后台」那一句、添加状态跟不跟同步、「关于这个插件」里移除那一行的一句。插件页（SettingsWindow.Plugins.cs）、介绍页、
// 各插件页底「关于这个插件」都读这里；新加插件在这里补齐，单测查每个插件都写了。
// 键同 App 的 Features.Key；Keys 的顺序 = App Feature 的先后（便签、提醒、状态屏 2026-12-11 起也是插件，片段 2026-12-22 起（PLAN-v48），照 mac）。
// 字照 mac 换成 Windows 的说法（菜单栏 → 托盘、App → 程序、访达 → 资源管理器、⌘ → Ctrl）；Windows 没有的（访达扩展、⌘X / ⌘V）不写。
namespace KittyTools.Core;

/// <summary>插件页里的一节：标题（中文原文，显示时 T）、这一节的插件（键）。</summary>
public sealed record PluginSection(string Title, IReadOnlyList<string> Plugins);

public static class PluginCatalog
{
    /// <summary>全部插件（App 里这台电脑用得了的另外筛，Features.IsAvailable）。</summary>
    public static readonly IReadOnlyList<string> Keys = new[]
    {
        "snippets", "notes", "reminders", "statusScreen", "windowSwitcher", "finderMenu", "keepAwake", "bluetoothSnooze", "smoothScroll", "appShortcuts",
        "windowLayout", "island",
    };

    /// <summary>插件页没添加的那几组（mac Feature.PluginGroup：按用途，这个先后；组内按 Keys 的先后，空的组不画）。</summary>
    public static readonly IReadOnlyList<string> Groups = new[] { "记录与提醒", "桌面", "键盘与鼠标", "睡眠与屏幕" };

    /// <summary>插件页最上面那一节（添加了的）。</summary>
    public const string AddedTitle = "已添加";

    /// <summary>归哪一组（mac pluginGroup）；不认识的键是空串（单测查每个插件都有）。</summary>
    public static string Group(string key) => key switch
    {
        "snippets" or "notes" or "reminders" => "记录与提醒",
        "finderMenu" or "windowSwitcher" or "windowLayout" or "island" => "桌面",
        "smoothScroll" or "appShortcuts" => "键盘与鼠标",
        "statusScreen" or "keepAwake" or "bluetoothSnooze" => "睡眠与屏幕",
        _ => string.Empty,
    };

    /// <summary>
    /// 插件页怎么分节（mac PluginsPage.groups，L3）：添加了的一节「已添加」在最上面，按 plugins 的先后；没添加的按用途分组。空的节不画。
    /// plugins：这台电脑上有的插件（按先后）。
    /// </summary>
    public static List<PluginSection> Sections(IReadOnlyList<string> plugins, IReadOnlySet<string> added)
        => Groups.Select(title => new PluginSection(title, plugins.Where(key => !added.Contains(key) && Group(key) == title).ToList()))
            .Prepend(new PluginSection(AddedTitle, plugins.Where(added.Contains).ToList()))
            .Where(section => section.Plugins.Count > 0)
            .ToList();

    /// <summary>介绍页「能做什么」：两三条（mac pluginPoints）。</summary>
    public static IReadOnlyList<string> Points(string key) => key switch
    {
        // PLAN-v48：同 mac pluginPoints（第二条的「App」换成「程序」）
        "snippets" => new[]
        {
            T("常用的一段文字存成片段：地址、签名、回复模板，在剪贴板面板里一按就粘"),
            T("给片段设一个关键词，在任何程序里打出来就换成全文；输密码时、你指定的程序里不展开"),
            T("片段里能留光标停的位置，也能插入最近复制的内容或当场填的字"),
        },
        "notes" => new[]
        {
            T("快速记一条，记完就收起来"), T("屏幕边缘的那一叠：鼠标靠过去就扇开，点开就能改"),
            T("Markdown 样式、任务清单、行内图片；能导出导入、几台电脑同步"),
        },
        "reminders" => new[]
        {
            T("一次、每天、每周、每月，或每隔一阵提醒一次"), T("到点用提示、屏幕边框或全屏提醒你，能稍后再响"), T("启动器里打一句话就能建一条"),
        },
        "statusScreen" => new[]
        {
            T("离开电脑时盖住所有屏幕，显示「马上回来」这类告示"), T("拦住键盘鼠标，擦屏幕、孩子乱按都不怕；按住 Esc 退出"),
            T("有哪些状态、各是什么样子都能自己改"),
        },
        "finderMenu" => new[]
        {
            T("在资源管理器里右键：新建文本文件、拷贝路径和名称"), T("移动、复制到选的文件夹，压缩和解压"), T("列上自己写的脚本；右键图片能拷贝图里的文字"),
        },
        "keepAwake" => new[]
        {
            // 第二条同 mac（PLAN-v45 R242「这些 App 开着时」）
            T("手动开一段：无限期、几小时，或到某一刻"), T("按时段自动开，比如工作日 9:00–18:00；也能在指定的程序开着时自动开"), T("可以只防系统睡眠、让屏幕照常熄"),
        },
        "bluetoothSnooze" => new[]
        {
            T("合上盖子睡下去时关掉蓝牙，放进包里不会被蓝牙鼠标、键盘弄醒"), T("醒来时只打开睡前自己关掉的蓝牙；接着外接显示器时不关"),
        },
        "smoothScroll" => new[]
        {
            T("普通鼠标的滚轮像触控板那样滑着滚；滑多久、一格滚多远都能调，按住 Alt 或 Win 能滚快、滚慢，按住 Ctrl 能平滑缩放"),
            T("鼠标单独反向，触控板不变；指针顶在屏幕边上拨滚轮能调亮度、音量"),
            T("在游戏、虚拟机、远程桌面这类自己管滚轮的程序里自动不平滑（反向照旧），也能自己加"),
        },
        "appShortcuts" => new[]
        {
            T("在任何程序里单独按住 Ctrl 一会儿，弹出它菜单里的全部快捷键，按菜单分组；按哪个键能换成 Alt、Shift、Win"),
            T("按着那个键再按别的键，这一下照常给程序；点一行直接执行"),
            T("点一下搜索框能留住，打字搜菜单里的名字；启动器里打字也搜得到当前程序的菜单项，没有快捷键的也算"),
        },
        // PLAN-v55：mac 归程序坞预览，这三条是 Windows 自己写的
        "windowSwitcher" => new[]
        {
            T("所有窗口的活缩略图一次排开，按最近用过的先后；快按一下回上一扇"),
            T("在上面就能关掉、最小化、退出程序，打字搜标题和程序名；启动器里也搜得到开着的窗口"),
            T("缩略图、程序图标、标题列表三种样式，几块屏、几个桌面的都能列"),
        },
        "windowLayout" => new[]
        {
            T("按快捷键把当前窗口摆到左右上下半屏、四个角、三分之一或三分之二，最大化、居中"),
            T("挪到上一块 / 下一块屏时大小和位置按比例换算；摆错了一键还原"), T("启动器、托盘菜单和鼠标按键里也能摆"),
        },
        // PLAN-v61：同 mac 刘海岛的三条，多一句两种形态（Windows 的刘海是画出来的）
        "island" => new[]
        {
            T("屏幕顶上一直有一块刘海，也能换成胶囊；点它叫出截图、录屏、识字这些快捷动作"),
            T("录屏计时、提醒倒数、正在播放的歌挂在刘海两边"),
            T("文件拖到刘海上先放着，点刘海拿出来打开、拖走或共享"),
        },
        _ => Array.Empty<string>(),
    };

    /// <summary>介绍页「怎么用」那一句（mac pluginHowTo；快捷键另外按动作列）。</summary>
    public static string HowTo(string key) => key switch
    {
        "snippets" => T("在剪贴板面板的「片段」里新建和粘贴；启动器里打 sn 直接打开"),
        "notes" => T("屏幕边缘的那一叠一直在；托盘、主界面和启动器里也有"),
        "reminders" => T("启动器里打一句话，或在托盘、主界面里新建"),
        "statusScreen" => T("从托盘、主界面或启动器进入"),
        "finderMenu" => T("添加后在资源管理器里右键；Windows 11 上在「显示更多选项」里"),
        "keepAwake" => T("托盘、主界面，或在启动器里打「awake 2小时」"),
        "bluetoothSnooze" => T("添加后自己工作，没有快捷键和菜单"),
        "smoothScroll" => T("添加后拨鼠标滚轮就是；按住 Alt 滚动临时不平滑，按住 Shift 左右滚"),
        "appShortcuts" => T("单独按住 Ctrl 约 1 秒（按哪个键、多久都能改）；不想长按的话在快捷键页另设一个组合"),
        "windowSwitcher" => T("按住 Alt 连按 `（美式键盘上数字 1 左边那颗）挑一扇，松开就切过去；键能改，也能换掉系统的 Alt+Tab"),
        "windowLayout" => T("添加后按 Ctrl+Alt+← → ↑ ↓ 摆到半屏、Ctrl+Alt+Enter 最大化；别的键在快捷键页里看和改"),
        "island" => T("点刘海、指针停在刘海上，或用快捷键打开"),
        _ => string.Empty,
    };

    /// <summary>「后台」那一行：添加着时在后台做什么（mac pluginBackground）。</summary>
    public static string Background(string key) => key switch
    {
        "snippets" => T("打开了「打关键词展开片段」、又有片段设了关键词时，看你打的字认关键词，不记录打的内容；一条都没设关键词时不听键盘"),
        "notes" => T("屏幕边缘一条细药丸；开着同步时跟着合"),
        "reminders" => T("等着下一条提醒；「开会、通话时」没选「照常提醒」的话，到点时看一眼别的程序有没有在用麦克风（不听声音），压着提醒时每 5 秒看一眼；一条都没有时什么都不跑"),
        "statusScreen" => T("没进入时什么都不跑"),
        // PLAN-v33：同 mac pluginBackground 的前半句
        "finderMenu" => T("只在你右键时动：资源管理器起一个 Kitty Tools 把要做的转过来"),
        // PLAN-v45 R242：设了「这些 App 开着时」每 5 秒看一眼正在运行的程序（mac「设了 App 时另看正在运行的 App」）
        "keepAwake" => T("开着时让系统别睡；设了 App 时每 5 秒看一眼正在运行的程序，没开时别的什么都不跑"),
        "bluetoothSnooze" => T("等着电脑睡下去；醒来时只打开睡前自己关掉的蓝牙"),
        "smoothScroll" => T("接住鼠标滚轮，在单独一条线程上滑出去；不碰触控板，没在滚时什么都不做"),
        "appShortcuts" => T("看着设的那个键有没有单独按住；按够了、或者在启动器里打字时才读一次前台程序的菜单，启动器收起半分钟后丢掉"),
        "windowSwitcher" => T("记着窗口用过的先后；切换器开着时才接管键盘，打开了「换掉系统的 Alt+Tab」才一直看着这一对键"),
        "windowLayout" => T("只在换窗口时看一眼放大镜开没开（要不要让键）；按下快捷键时才读写那一扇窗口，记着摆之前的大小好还原"),
        "island" => T("看着指针有没有停在刘海上、前台是不是全屏；开着文件暂存时看有没有拖着文件靠近，打开了正在播放才读播放信息，放歌时听那个程序的声音算跳动条的高低（不保存，能单独关掉）"),
        _ => string.Empty,
    };

    /// <summary>
    /// 添加状态跟不跟同步（mac syncsAddition；看 Sync/SettingsSyncMap 里有没有 feature.&lt;键&gt;）：片段、便签、提醒、状态屏和 mac 互通，
    /// 保持唤醒、App 快捷键只在 Windows 之间；资源管理器右键、睡眠关蓝牙、平滑滚动跟着这台电脑（注册表、盖子、鼠标）；窗口切换器、窗口布局
    /// 同 mac 不跟（一添加就占一整套键）。
    /// </summary>
    public static bool SyncsAddition(string key)
        => key is not ("finderMenu" or "bluetoothSnooze" or "smoothScroll" or "windowSwitcher" or "windowLayout");

    /// <summary>「同步」那一行。</summary>
    public static string SyncText(string key)
        => SyncsAddition(key) ? T("在一台电脑上添加，同步的几台都添加") : T("只在这台电脑上添加，不跟着同步");

    /// <summary>「关于这个插件」最后一行「X插件 / 移除」的说明（mac PluginAboutSection.detail）。</summary>
    public static string RemoveDetail(string key) => key switch
    {
        "bluetoothSnooze" => T("移除后睡眠时不再关蓝牙（关着的先打开）；设置留着，再添加就回来"),
        "smoothScroll" => T("移除后鼠标滚轮回到系统原样（也不反向）；设置留着，再添加就回来"),
        "appShortcuts" => T("移除后按住那个键不再弹出，快捷键页里也没有它；设置留着，再添加就回来"),
        // Windows 自己的：右键菜单写在注册表里，移除就删干净（mac 访达右键用默认那句）
        "finderMenu" => T("移除后资源管理器右键里的「Kitty Tools」整项删掉；设置留着，再添加就回来"),
        "windowSwitcher" => T("移除后它的快捷键不再响应，Alt+Tab 还给系统；设置留着，再添加就回来"),
        "island" => T("移除后屏幕顶上不再有刘海、两边不挂计时；提示照常弹。设置留着，再添加就回来"),
        "windowLayout" => T("移除后它的快捷键交还给系统和别的程序；改过的键留着，再添加就回来"),
        _ => T("移除后托盘、主界面、启动器、快捷键里都没有它，设置和数据留着，再添加就回来"),
    };
}
