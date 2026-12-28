// 一条日志归哪个功能（PLAN-v58，PLAN-v46 L2 A）：mac 在调用处写 Log.screenshot.info(…)，Windows 有一千多处 Log.Info("scroll.begin …")，
// 一处都不改写，按话的前缀（第一个点或空格之前）查这张表。功能的名字用 mac Log.swift 的 Channel.area（= Feature 的 rawValue 加外壳那几个），
// 两边的日志、诊断包看着是一样的；mac 没有的只有 probe（自检开关下的，平时不出现）。
// 新起一个前缀要在这里登记（单测 LogContentTests 扫源码：没登记的报出来）；没登记的运行时算 app，不丢。
namespace KittyTools.Core;

public static class LogAreas
{
    public const string App = "app";

    /// <summary>自检探针（只在命令行开关下跑）。</summary>
    public const string Probe = "probe";

    private static readonly (string Area, string Prefixes)[] Table =
    [
        (App, "app settings tray overlay home notice notice-buttons theme motion acrylic transparent-backdrop footer ticker hidden wndproc xaml l10n " +
              "crash instance autostart shortcut setup uninstall idle foreground elev escape keys screen-reader onboarding whats-new changelog demo " +
              "peekcat dpi comet cred history shell ports clip window windows panel shadow features log screens system diagnostics paste"),
        ("hotkeys", "hotkey hotkeys mouse-buttons"),
        ("storage", "backup archive recovery db"),
        ("sync", "sync settings-sync"),
        ("update", "update"),
        ("links", "links"),
        ("island", "nowplaying island capsule shelf"),
        ("clipboard", "clipboard paste-queue palette linkpreview winv"),
        ("snippets", "snippet-typing"),
        ("launcher", "launcher files everything script"),
        ("translate", "translate selection lang speech serviceicon"),
        ("screenshot", "screenshot shots shot pin scroll clothesline long-annotate share desktop-icons ocr shot-toss upload hdr"),
        ("record", "record audio wgc d3d mp4 video video-frames camera"),
        ("notes", "notes"),
        ("reminders", "reminder"),
        ("statusScreen", "status"),
        ("finderMenu", "explorer"),
        ("keepAwake", "keep-awake"),
        ("bluetoothSnooze", "bluetooth-snooze"),
        ("smoothScroll", "smooth-scroll brightness"),
        ("appShortcuts", "app-shortcuts"),
        ("windowLayout", "window-layout"),
        ("windowSwitcher", "switcher"),
        (Probe, "probe ui-snapshots snapshot memprobe recmem a11y test-pattern translate-live update-e2e smoke icon-outline screen-strip height-anim " +
                "hud-close notice-anim notice-screen toolbar-anim clothesline-screen avsync media motion-screen overlay-screen"),
    ];

    private static readonly Dictionary<string, string> ByPrefix = Table
        .SelectMany(row => row.Prefixes.Split(' ').Select(prefix => (Prefix: prefix, row.Area)))
        .ToDictionary(pair => pair.Prefix, pair => pair.Area, StringComparer.Ordinal);

    /// <summary>「scroll.begin mode=auto」→ screenshot；「xxx-probe …」一律是自检。</summary>
    public static string Of(string message) => Find(Prefix(message)) ?? App;

    /// <summary>话的前缀：开头那一串小写字母、数字、连字符，后面跟着点、空格或者没有了。</summary>
    public static string Prefix(string message)
    {
        var end = 0;
        while (end < message.Length && (char.IsAsciiLetterLower(message[end]) || char.IsAsciiDigit(message[end]) || message[end] == '-'))
        {
            end++;
        }

        return end == message.Length || message[end] is '.' or ' ' ? message[..end] : string.Empty;
    }

    /// <summary>登记过的前缀归哪个功能；没登记的 null（单测用它报出来）。</summary>
    public static string? Find(string prefix)
        => prefix.EndsWith("-probe", StringComparison.Ordinal) ? Probe : ByPrefix.GetValueOrDefault(prefix);

    /// <summary>
    /// 选单里功能的名字（mac LogViewerModel.areaTitle）：功能、插件用设置里那一页的名字（页的键就是 mac 的 area），外壳那几块另起；
    /// 认不出的写原名。
    /// </summary>
    public static string Title(string area) => area switch
    {
        App => T("通用"),
        "hotkeys" => T("快捷键"),
        "storage" => T("数据与备份"),
        "sync" => T("同步"),
        "update" => T("应用内更新"),
        "links" => T("外部调用"),
        "island" => T("顶部胶囊"),
        Probe => T("自检"),
        _ => SettingsIndex.PageTitles.ContainsKey(area) ? SettingsIndex.PageTitle(area) : area,
    };
}
