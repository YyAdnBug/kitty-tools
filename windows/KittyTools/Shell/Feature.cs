// 能单独关掉的功能（第三版 §2.3，照 mac 的 Shell/Feature.swift）：剪贴板、翻译、启动器、截图、录屏、便签（PLAN-v13）、状态屏（PLAN-v12 N5）、提醒（N6）。
// 关掉 = 热键不注册、托盘里不显示、后台工作停掉、设置里那一页变灰并写明「已关闭」；
// 数据层照常（库照开、每日备份照做），设置和快捷键原样留着，打开立即回来、不用重启。
// 没存过 = 开（PLAN-v10 D2，2026-10-29：启动器、录屏都对齐 mac 了，0.1.0 默认打开；发版冒烟里哪样过不了就只把它改回默认关）。
// 插件（PLAN-v20 K2，mac Feature.plugins / isPlugin，f48c5d2e）：也是一个 Feature，开关就是「添加 / 移除」；和功能的区别只在露不露面——
// 新做的插件没存过 = 没添加（新装、升级都不添加）；没添加的不进设置侧栏（也不进「已关闭」）、设置搜索、「功能」列表、主界面的「N 个功能关着」；
// 添加了进 设置 › 插件「已添加」、托盘、主界面、快捷键页、速查表、启动器。Windows 有保持唤醒、睡眠关蓝牙、平滑滚动（PLAN-v31）、App 快捷键（PLAN-v32）、
// 资源管理器右键（PLAN-v33）、窗口切换器和窗口布局（PLAN-v55），PLAN-v44 复查起便签、提醒、状态屏、PLAN-v48 起片段也照 mac 改成插件（推翻 PLAN-v20 P8）：照旧用原来的键和「没存过 = 添加着」
// （DefaultOn：导出、同步里「没有这一项 = 默认值」，改了会把没拨过的悄悄关掉），新装照旧写成关（SettingsSidebar.SeedNewInstall）。
// 这台电脑上没有的插件（IsAvailable：睡眠关蓝牙要有盖子）哪儿都不出现、读成关。插件的分组、介绍页的几行在 Core PluginCatalog。
// 片段（PLAN-v29 C1，mac 0.10.6 6d16abd9；PLAN-v48 起是插件，mac d10dcf0d）：从剪贴板里分出来的。片段的数据仍在剪贴板库里、界面仍是剪贴板面板
// （剪贴板关着时面板里只剩片段）；没存过 = 添加着（升级上来照旧，不迁移：没片段设关键词时不听键盘）。快捷键页、托盘、主界面里照旧挨着剪贴板
// （ActionSections 那一节算功能的，看它原本打头的剪贴板）。
using KittyTools.Infrastructure;

namespace KittyTools;

// 顺序 = 设置侧栏、通用页「功能」、引导、插件页的顺序（PLAN-v16 G2，同 mac M3）；存的是 Key，不是序号。
internal enum Feature
{
    Clipboard,
    Launcher,
    Translate,
    Screenshot,
    Recording,

    /// <summary>片段（插件，PLAN-v48，同 mac 排在插件最前面；PLAN-v29 C1 从剪贴板里分出来）。</summary>
    Snippets,
    Notes,
    Reminders,
    StatusScreen,

    /// <summary>窗口切换器（插件，PLAN-v55）：mac 归「程序坞预览」的「切换窗口」，Windows 没有程序坞、单独一个，位置照那一个。</summary>
    WindowSwitcher,

    /// <summary>资源管理器右键（插件，PLAN-v33，mac 访达右键：同 mac 排在保持唤醒前面）：只写 HKCU 的经典右键菜单。</summary>
    FinderMenu,

    /// <summary>保持唤醒（插件，PLAN-v20 K1）。</summary>
    KeepAwake,

    /// <summary>睡眠关蓝牙（插件，PLAN-v31，同 mac 排在保持唤醒后面）：只在有盖子的电脑上有（IsAvailable）。</summary>
    BluetoothSnooze,

    /// <summary>平滑滚动（插件，PLAN-v31）。</summary>
    SmoothScroll,
    /// <summary>App 快捷键（插件，PLAN-v32）：单独按住一个修饰键，看前台程序菜单里的全部快捷键；启动器里搜前台程序的菜单项。</summary>
    AppShortcuts,

    /// <summary>窗口布局（插件，PLAN-v55，同 mac windowLayout）：按快捷键把前台窗口摆到半屏、三分之一、最大化或另一块屏。</summary>
    WindowLayout,

    /// <summary>插件「刘海岛」（PLAN-v61）：屏幕顶上常驻的刘海 / 胶囊；关着时提示照常弹。</summary>
    Island,
}

internal static class Features
{
    public static string Key(Feature feature) => feature switch
    {
        Feature.Clipboard => "clipboard",
        Feature.Snippets => "snippets",
        Feature.Translate => "translate",
        Feature.Launcher => "launcher",
        Feature.Recording => "recording",
        Feature.Notes => "notes",
        Feature.StatusScreen => "statusScreen",
        Feature.Reminders => "reminders",
        Feature.KeepAwake => "keepAwake",
        Feature.BluetoothSnooze => "bluetoothSnooze",
        Feature.SmoothScroll => "smoothScroll",
        Feature.AppShortcuts => "appShortcuts",
        Feature.FinderMenu => "finderMenu",
        Feature.WindowSwitcher => "windowSwitcher",
        Feature.WindowLayout => "windowLayout",
        Feature.Island => "island",
        _ => "screenshot",
    };

    /// <summary>插件（mac Feature.plugins）；别的是功能。</summary>
    public static bool IsPlugin(Feature feature)
        => feature is Feature.Snippets or Feature.Notes or Feature.Reminders or Feature.StatusScreen or Feature.KeepAwake or Feature.BluetoothSnooze
            or Feature.SmoothScroll or Feature.AppShortcuts or Feature.FinderMenu or Feature.WindowSwitcher or Feature.WindowLayout
            or Feature.Island;

    /// <summary>
    /// 没存过时开不开（mac Feature.defaultOn）：功能开；从功能转过来的片段、便签、提醒、状态屏照旧开（升级上来什么都不变）；新做的插件不添加。
    /// 刘海岛新装、升级都添加着（用户 2026-12-30 拍板，有意和 mac 不同，PLAN-v61）：它不进 AllKeys，新装也不写成关。
    /// 全 App 只有这一套：新装插件都不添加靠的是第一次启动把开关明写进设置（AllKeys → SeedNewInstall），不是改它。
    /// </summary>
    public static bool DefaultOn(Feature feature)
        => !IsPlugin(feature) || feature is Feature.Snippets or Feature.Notes or Feature.Reminders or Feature.StatusScreen or Feature.Island;

    /// <summary>这台电脑上有没有这个插件（mac Feature.isAvailable）：睡眠关蓝牙只在有盖子的电脑上有。没有的不进全部插件、启动器，开关读成关。</summary>
    public static bool IsAvailable(Feature feature) => feature != Feature.BluetoothSnooze || BluetoothSnoozeHost.HasLid;

    /// <summary>「功能」列表、引导上面那一组、主界面关着几个：不含插件。</summary>
    public static IEnumerable<Feature> Listed => Enum.GetValues<Feature>().Where(feature => !IsPlugin(feature));

    public static IEnumerable<Feature> Plugins => Enum.GetValues<Feature>().Where(feature => IsPlugin(feature) && IsAvailable(feature));

    /// <summary>
    /// 插件要的授权（mac pluginPermissions，介绍页「要的授权」那一组）：名字、为什么要；不要授权的是 null。Windows 上只有睡眠关蓝牙要
    /// （设置 › 隐私和安全性 › 无线电「允许应用控制设备无线电」）；别的只写这个用户自己的注册表、钩子不用另外授权。
    /// </summary>
    public static (string Title, string Reason)? PluginPermission(Feature feature) => feature == Feature.BluetoothSnooze
        ? (T("控制无线电"), T("开关蓝牙；没有它这个插件什么都不做"))
        : null;

    /// <summary>启动器里打这些词（或名字）时，没添加的插件出「添加…插件」那一行（mac pluginWords）。</summary>
    public static IReadOnlyList<string> PluginWords(Feature feature) => feature switch
    {
        // PLAN-v44 复查：便签、提醒、状态屏改成插件，PLAN-v48 片段也是，词同 mac Feature.pluginWords
        Feature.Snippets => new[] { "片段", "文本展开", "文字片段", "关键词展开", "snippet", "snippets", "text expansion" },
        Feature.Notes => new[] { "便签", "笔记", "记一条", "note", "notes", "quick note", "sticky" },
        Feature.Reminders => new[] { "提醒", "闹钟", "remind", "reminder", "reminders", "alarm" },
        Feature.StatusScreen => new[] { "状态屏", "请勿触碰", "status", "status screen", "do not touch" },
        // PLAN-v31，同 mac Feature.pluginWords（mac 的 lid / bluesnooze 这类英文词只留通用的）
        Feature.BluetoothSnooze => new[] { "蓝牙", "睡眠关蓝牙", "合盖", "休眠", "bluetooth", "sleep bluetooth", "lid" },
        Feature.SmoothScroll => new[]
        {
            "平滑滚动", "平滑", "滚轮", "鼠标滚轮", "鼠标反向", "滚动方向", "smooth", "scroll", "smooth scrolling", "mouse wheel", "scroll wheel",
            "reverse scrolling",
        },
        Feature.AppShortcuts => new[] { "快捷键", "快捷键列表", "app 快捷键", "按住", "cheatsheet", "shortcuts", "app shortcuts", "菜单项" },
        // PLAN-v33，同 mac Feature.pluginWords（finder 换成 explorer）
        Feature.FinderMenu => new[] { "资源管理器右键", "右键菜单", "访达右键", "explorer", "context menu", "right click", "压缩", "解压" },
        // PLAN-v55：切换器的词是 mac「切换窗口」那一组的搜索词，窗口布局同 mac Feature.pluginWords
        Feature.WindowSwitcher => new[]
        {
            "窗口切换器", "切换窗口", "窗口切换", "所有窗口", "窗口缩略图", "任务切换", "alt tab", "alt+tab", "window switcher", "switch windows", "switcher",
        },
        Feature.WindowLayout => new[]
        {
            "窗口布局", "窗口", "分屏", "半屏", "左半", "右半", "最大化", "居中", "三分之一", "窗口管理", "window", "window layout", "window manager", "snap",
            "tile", "tiling", "maximize", "half",
        },
        // PLAN-v61，同 mac Feature.pluginWords
        Feature.Island => new[] { "刘海岛", "刘海", "灵动岛", "顶部胶囊", "island", "notch", "dynamic island", "shelf" },
        _ => new[] { "awake", "保持唤醒", "防息屏", "防止睡眠", "不睡眠", "唤醒", "咖啡因", "caffeinate" },
    };

    public static IEnumerable<KittyTools.Core.PluginInfo> PluginInfos
        => Plugins.Select(plugin => new KittyTools.Core.PluginInfo(Key(plugin), Title(plugin), Blurb(plugin), PluginWords(plugin)));

    /// <summary>功能名（显示用，跟着界面语言；PLAN-v37）。别拿它当键存、比。</summary>
    public static string Title(Feature feature) => feature switch
    {
        Feature.Clipboard => T("剪贴板"),
        Feature.Snippets => Core.L10n.Id("settings.page.snippets", "片段"), // 同字不同义：「片段」这个种类英文是单数 Snippet
        Feature.Translate => T("翻译"),
        Feature.Launcher => T("启动器"),
        Feature.Recording => T("录制"), // 同 mac 的页名（REVIEW R91）
        Feature.Notes => T("便签"),
        Feature.StatusScreen => T("状态屏"),
        Feature.Reminders => T("提醒"),
        Feature.KeepAwake => T("保持唤醒"),
        Feature.BluetoothSnooze => T("睡眠关蓝牙"),
        Feature.SmoothScroll => T("平滑滚动"),
        Feature.AppShortcuts => T("App 快捷键"),
        Feature.FinderMenu => T("资源管理器右键"),
        Feature.WindowSwitcher => T("窗口切换器"),
        Feature.WindowLayout => T("窗口布局"),
        Feature.Island => T("刘海岛"),
        _ => T("截图"),
    };

    public static string Blurb(Feature feature) => feature switch
    {
        Feature.Clipboard => T("记下复制过的文字、图片和文件，随时找回来粘贴"),
        Feature.Snippets => T("常用的文字存成片段，打关键词就展开"),
        Feature.Translate => T("划词、输入、截图翻译，复制即译"),
        Feature.Launcher => T("一个搜索框：打开应用、文件和网页，顺手算算式"),
        Feature.Recording => T("录屏和录音"),
        Feature.Notes => T("快速记一条，屏幕边缘的便签"),
        Feature.StatusScreen => T("盖住屏幕、拦住键盘鼠标的告示"),
        Feature.Reminders => T("到点提醒你：一次、每天、每周或每隔一阵"),
        Feature.KeepAwake => T("不让电脑睡、不让屏幕熄：手动开一段，或按时段自动开"),
        Feature.BluetoothSnooze => T("合上盖子睡着时关掉蓝牙，醒来再打开：放进包里不会被蓝牙键鼠弄醒"),
        Feature.SmoothScroll => T("鼠标滚轮像触控板那样滑着滚，鼠标单独反向，按程序停用"),
        Feature.AppShortcuts => T("单独按住 Ctrl（能换成 Alt、Shift、Win）一会儿，列出当前程序菜单里的全部快捷键"),
        Feature.FinderMenu => T("在资源管理器里右键：新建文件、拷贝路径、移动复制、压缩解压"),
        Feature.WindowSwitcher => T("一次看所有窗口的缩略图，按住挑、松开就切过去；能换掉系统的 Alt+Tab"),
        Feature.WindowLayout => T("按快捷键把当前窗口摆到半屏、三分之一、最大化或另一块屏"),
        Feature.Island => T("屏幕顶上一块刘海：点它叫出快捷动作，录屏计时、提醒倒数、正在播放挂在两边"),
        _ => T("框选截图、识别图中文字、钉在屏幕上"),
    };

    /// <summary>
    /// 新装时明写成开 / 关的那些键（SettingsSidebar.SeedNewInstall）：没存过时开着的（功能，和片段、便签、提醒、状态屏）；
    /// 别的插件新装也是没添加，靠「没存过」就够了。
    /// </summary>
    public static IEnumerable<string> AllKeys => Enum.GetValues<Feature>().Where(feature => DefaultOn(feature) && feature != Feature.Island).Select(Key);

    /// <summary>开着的功能的键（新功能标记：功能关着不标）。</summary>
    public static HashSet<string> EnabledKeys => Enum.GetValues<Feature>().Where(IsOn).Select(Key).ToHashSet();

    /// <summary>设置侧栏的页对应哪个功能（通用、快捷键、关于不是）。</summary>
    public static Feature? ForPage(string page) => page switch
    {
        "clipboard" => Feature.Clipboard,
        "snippets" => Feature.Snippets,
        "launcher" => Feature.Launcher,
        "translate" => Feature.Translate,
        "screenshot" => Feature.Screenshot,
        "record" => Feature.Recording,
        "notes" => Feature.Notes,
        "reminders" => Feature.Reminders,
        "statusScreen" => Feature.StatusScreen,
        "keepAwake" => Feature.KeepAwake,
        "bluetoothSnooze" => Feature.BluetoothSnooze,
        "smoothScroll" => Feature.SmoothScroll,
        "appShortcuts" => Feature.AppShortcuts,
        "finderMenu" => Feature.FinderMenu,
        "windowSwitcher" => Feature.WindowSwitcher,
        "windowLayout" => Feature.WindowLayout,
        "island" => Feature.Island,
        _ => null,
    };

    /// <summary>没存过 = DefaultOn；拨过的照用户的。</summary>
    public static bool IsOn(Feature feature)
        => IsAvailable(feature) &&
           (SettingsService.Current.Features is { } map && map.TryGetValue(Key(feature), out var on) ? on : DefaultOn(feature));

    public static void Set(Feature feature, bool on)
    {
        SettingsService.Current.Features ??= new Dictionary<string, bool>();
        SettingsService.Current.Features[Key(feature)] = on;
        SettingsService.Save();
    }

    /// <summary>这个热键动作现在用得上：它归的功能开着；打开主界面不归哪个功能，一直在（同 mac HotKeyAction.feature 为 nil）。</summary>
    public static bool IsOnFor(string action) => action == HotKeyActions.Home || IsOn(ForHotKey(action));

    /// <summary>这个热键动作属于哪个功能（关掉那个功能就不注册它）；打开主界面不归哪个功能，看开没开用 IsOnFor。</summary>
    public static Feature ForHotKey(string action) => action switch
    {
        HotKeyActions.Clipboard or HotKeyActions.PasteNext => Feature.Clipboard,
        HotKeyActions.Snippets => Feature.Snippets,
        HotKeyActions.Launcher => Feature.Launcher,
        HotKeyActions.SelectionTranslate or HotKeyActions.InputTranslate or HotKeyActions.ScreenshotTranslate
            or HotKeyActions.TranslateReplace => Feature.Translate,
        HotKeyActions.Record or HotKeyActions.Audio or HotKeyActions.RecordPause => Feature.Recording,
        HotKeyActions.StatusScreen => Feature.StatusScreen,
        HotKeyActions.ReminderNew => Feature.Reminders,
        HotKeyActions.NoteCapture or HotKeyActions.NoteNew or HotKeyActions.NoteAll or HotKeyActions.NoteDeck
            or HotKeyActions.NoteFromSelection => Feature.Notes,
        HotKeyActions.KeepAwake => Feature.KeepAwake,
        HotKeyActions.AppShortcuts => Feature.AppShortcuts,
        HotKeyActions.WindowSwitcher or HotKeyActions.WindowSwitcherApp or HotKeyActions.WindowSwitcherScreen => Feature.WindowSwitcher,
        HotKeyActions.Island => Feature.Island,
        _ when Core.WindowLayoutActions.Contains(action) => Feature.WindowLayout,
        _ => Feature.Screenshot,
    };
}
