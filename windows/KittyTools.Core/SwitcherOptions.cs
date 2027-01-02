// 窗口切换器（插件，PLAN-v55）的设置（照 mac DockPreview/SwitcherOptions.swift，f50c5fbe）：每次打开切换器读一次、之后都传值。
// 存的字和 mac 一样（枚举名写成小写），设置同步两边互认；没存过的、认不出的值按默认（导入的文件、手改的设置都可能带进怪值）。
// 没搬 mac 界面上已经删掉的三样（卡片标题、角标、出现前等多久）和「没有窗口的 App」（Windows 没有这种程序）。
namespace KittyTools.Core;

/// <summary>样式：每扇窗口一张活缩略图 / 一排大图标 / 一列标题。</summary>
public enum SwitcherLook
{
    Thumbnails,
    Icons,
    Titles,
}

/// <summary>多大：自动 = 窗口少放大、多了缩小；小中大是定的，排不下才缩。</summary>
public enum SwitcherSize
{
    Auto,
    Small,
    Medium,
    Large,
}

/// <summary>松开修饰键后：切过去 / 面板一直开着，Enter 或点一张才切。</summary>
public enum SwitcherRelease
{
    Focus,
    Stay,
}

/// <summary>面板出在哪块屏：鼠标所在的 / 前台窗口所在的 / 主屏。</summary>
public enum SwitcherScreen
{
    Mouse,
    Front,
    Main,
}

/// <summary>最小化的窗口：和别的一样按顺序列 / 排在最后 / 不列。</summary>
public enum SwitcherTucked
{
    Show,
    Last,
    Hide,
}

/// <summary>
/// 列哪些：全部 / 只列当前程序的 / 只列面板出在的那块屏幕上的（三个快捷键各一种，不是存着的设置；mac WindowSwitcher.Scope）。
/// </summary>
public enum SwitcherScope
{
    All,
    FrontApp,
    Screen,
}

/// <summary>排法：最近用过 / 按程序分组（同一个程序的挨着，程序之间按最近用过）。</summary>
public enum SwitcherOrder
{
    Recent,
    App,
}

public sealed record SwitcherOptions
{
    public SwitcherLook Look { get; init; } = SwitcherLook.Thumbnails;

    public SwitcherSize Size { get; init; } = SwitcherSize.Auto;

    /// <summary>图标样式里同一个程序合成一格。</summary>
    public bool Merges { get; init; }

    /// <summary>预览所选窗口：选中的那扇在它原来的位置盖一层。</summary>
    public bool Preview { get; init; }

    public SwitcherRelease Release { get; init; } = SwitcherRelease.Focus;

    public SwitcherScreen Screen { get; init; } = SwitcherScreen.Mouse;

    public SwitcherTucked Tucked { get; init; } = SwitcherTucked.Last;

    public SwitcherOrder Order { get; init; } = SwitcherOrder.Recent;

    /// <summary>列不列别的虚拟桌面上的。</summary>
    public bool OtherDesktops { get; init; } = true;

    /// <summary>列不列别的屏幕上的（面板出在的那块之外）。</summary>
    public bool OtherScreens { get; init; } = true;

    /// <summary>这一次按这个范围列要用的设置：只列这块屏幕上的，别的桌面、别的屏幕上的都不列，不管设置里开没开（mac trigger 里的 .screen）。</summary>
    public SwitcherOptions Scoped(SwitcherScope scope)
        => scope == SwitcherScope.Screen ? this with { OtherDesktops = false, OtherScreens = false } : this;

    /// <summary>存的字：枚举名的小写（和 mac 的 rawValue 一样）。</summary>
    public static string Key<T>(T value)
        where T : struct, Enum
        => value.ToString().ToLowerInvariant();

    /// <summary>一种设置能存的全部字，按界面上的先后。</summary>
    public static string[] Keys<T>()
        where T : struct, Enum
        => Enum.GetValues<T>().Select(value => Key(value)).ToArray();

    /// <summary>读存的字；没有、认不出的给 fallback（大小写要一样，同 mac）。</summary>
    public static T Parse<T>(string? text, T fallback)
        where T : struct, Enum
    {
        foreach (var value in Enum.GetValues<T>())
        {
            if (Key(value) == text)
            {
                return value;
            }
        }

        return fallback;
    }
}
