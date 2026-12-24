// 窗口切换器（插件，PLAN-v55）的设置，键名同 mac Prefs.dockPreviewSwitcher*（去掉 dockPreview）。看样子的十样和 mac 同步；不列的程序存 exe 名、
// 「换掉系统的 Alt+Tab」Windows 独有，这两样只在 Windows 之间同步。能存哪些字、认不出时按哪个，在 Core SwitcherOptions。
using KittyTools.Core;

namespace KittyTools.Infrastructure;

internal sealed partial class Settings
{
    /// <summary>样式：thumbnails（默认）/ icons / titles。</summary>
    public string SwitcherLook { get; set; } = "thumbnails";

    /// <summary>大小：auto（默认）/ small / medium / large。</summary>
    public string SwitcherSize { get; set; } = "auto";

    /// <summary>图标样式里同一个程序合成一格（默认关）。</summary>
    public bool SwitcherMerges { get; set; }

    /// <summary>预览所选窗口（默认关）。</summary>
    public bool SwitcherPreview { get; set; }

    /// <summary>松开修饰键后：focus（默认，切过去）/ stay（保持开着）。</summary>
    public string SwitcherRelease { get; set; } = "focus";

    /// <summary>显示在：mouse（默认）/ front / main。</summary>
    public string SwitcherScreen { get; set; } = "mouse";

    /// <summary>最小化的：show / last（默认，排在最后）/ hide。</summary>
    public string SwitcherTucked { get; set; } = "last";

    /// <summary>排序：recent（默认）/ app（按程序分组）。</summary>
    public string SwitcherOrder { get; set; } = "recent";

    /// <summary>列不列别的桌面上的、别的屏幕上的（默认都列）。</summary>
    public bool SwitcherSpaces { get; set; } = true;

    public bool SwitcherScreens { get; set; } = true;

    /// <summary>不列这些程序（exe 名，不分大小写）；启动器里搜窗口也不列。</summary>
    public List<string> SwitcherExcludedApps { get; set; } = new();

    /// <summary>换掉系统的 Alt+Tab（默认关，mac 的「换掉系统的 ⌘Tab」）：低级键盘钩子，见 WindowSwitcher/SwitcherHook.cs。</summary>
    public bool SwitcherReplacesAltTab { get; set; }

    /// <summary>这些字合成一份，每次打开切换器读一次。</summary>
    public SwitcherOptions SwitcherChoices()
    {
        var usual = new SwitcherOptions();
        return new SwitcherOptions
        {
            Look = SwitcherOptions.Parse(SwitcherLook, usual.Look),
            Size = SwitcherOptions.Parse(SwitcherSize, usual.Size),
            Merges = SwitcherMerges,
            Preview = SwitcherPreview,
            Release = SwitcherOptions.Parse(SwitcherRelease, usual.Release),
            Screen = SwitcherOptions.Parse(SwitcherScreen, usual.Screen),
            Tucked = SwitcherOptions.Parse(SwitcherTucked, usual.Tucked),
            Order = SwitcherOptions.Parse(SwitcherOrder, usual.Order),
            OtherDesktops = SwitcherSpaces,
            OtherScreens = SwitcherScreens,
        };
    }
}
