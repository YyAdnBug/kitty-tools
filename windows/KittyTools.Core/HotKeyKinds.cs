// 设置 › 快捷键 顶上那排分段的四类（PLAN-v53，照 mac HotkeysTab.Kind，2026-12-20 用户：快捷键太多、要滚到底；纯函数配单测）：
// 文字与搜索、截图与录制（连「截图时」两组）、插件——和侧栏同一套分组，一节归它打头那个动作的功能在侧栏的组；不归哪个功能的（打开主界面）和
// 整页的设置（全屏游戏时停用、面板里的按键和「全部恢复默认」、停用的程序）在「通用」。空了的一类不出；搜索、「快捷键 ›」直达时先换到那一类。
namespace KittyTools.Core;

public enum HotKeyKind
{
    Text,
    Capture,
    Plugins,
    General,
}

public static class HotKeyKinds
{
    public static string Title(HotKeyKind kind) => kind switch
    {
        HotKeyKind.Text => T("文字与搜索"),
        HotKeyKind.Capture => T("截图与录制"),
        HotKeyKind.Plugins => T("插件"),
        _ => T("通用"),
    };

    /// <summary>一节归哪一类：page 是它打头那个动作的功能的设置页；null = 不归哪个功能。</summary>
    public static HotKeyKind Of(string? page)
        => page is null ? HotKeyKind.General
            : PluginCatalog.Keys.Contains(page) ? HotKeyKind.Plugins
            : SettingsSidebar.GroupTitle(page) switch
            {
                "文字与搜索" => HotKeyKind.Text,
                "截图与录制" => HotKeyKind.Capture,
                _ => HotKeyKind.General,
            };

    /// <summary>快捷键页的设置项（SettingsIndex 的 id）在哪一类：直达那一行时先换过去。</summary>
    public static HotKeyKind OfItem(string id) => id is "hotkeys.pinsClose" or "hotkeys.shotTools" or "hotkeys.shotOutput" ? HotKeyKind.Capture : HotKeyKind.General;

    /// <summary>此刻出哪几类：有快捷键的那几类（filled）；通用一直有；截图开着时截图与录制至少有「截图时」两组。</summary>
    public static List<HotKeyKind> Shown(IEnumerable<HotKeyKind> filled, bool screenshotOn)
    {
        var kinds = filled.ToHashSet();
        return Enum.GetValues<HotKeyKind>()
            .Where(kind => kinds.Contains(kind) || kind == HotKeyKind.General || (kind == HotKeyKind.Capture && screenshotOn))
            .ToList();
    }
}
