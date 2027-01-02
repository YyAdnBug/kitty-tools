// 托盘右键菜单排成什么样（PLAN-v29 M4，照 mac Shell/StatusMenuLayout.swift，mac 0.10.5 bcba5fbe「右键菜单改短、固定」，issue #60）。
// 原来托盘把全部动作平铺一遍；主界面是全部功能一览、能藏能排，右键只留常用的和开关：
// ① 正在进行的放最上面：录着时「停止录屏 / 录音」「暂停 / 继续」，有钉图时「隐藏 / 显示全部钉图」「关闭全部钉图」，排着粘贴队列时
//    「粘贴下一条」「停止粘贴队列」（PLAN-v40 R201，mac b6e5cc9a）；有新版本时的「更新到 x…」由 TrayMenu 放在更上面（同 mac buildStatusMenu）；
// ② 四个常用：剪贴板历史、启动器、截图、划词翻译（功能关着的不列）。PLAN-v40 R204 起同 mac：原来托盘里不列划词翻译（一点托盘原来的程序
//    就不在前台了），现在托盘里点它先把前台还给点托盘之前在用的那扇窗口再取字（TrayMenu.Make）；
// ③ 每一族一行：多于一项的是子菜单（= 那一节，同名同序，最上面有的也在里面），只有一项的直接一行；提醒、状态屏、保持唤醒照旧是
//    自己的子菜单；一节里的动作都已经在最上面、又没有别的的（剪贴板与启动器）不另列；「复制即译」在「翻译 ›」里打勾；
// ④ 「暂停记录剪贴板」和「在「X」中停用快捷键」一组（暂停记录没暂停时是子菜单：忽略下一次复制 ｜ 15 分钟、1 小时、直到我恢复，mac 8dc4b540 U6，
//    画在 TrayMenu）；⑤ 设置…、关于、检查更新…、退出。
// mac「菜单栏图标的显示和样式」那两行 Windows 没有（托盘图标由系统管）；在状态屏里点托盘图标直接退出（PLAN-v29 第 1 批，Shell/Tray.cs），
// 菜单里不用 mac 的「退出「X」」那一项。纯函数配单测；画成 Win32 菜单在 Shell/TrayMenu.cs。
namespace KittyTools.Core;

public enum TrayEntryKind
{
    /// <summary>一行动作（Id = 动作名），右边是它的快捷键。</summary>
    Action,

    /// <summary>一行不是全局动作的（Id 见 TrayMenuLayout 的几个常量）：钉图、开关、设置那一组。</summary>
    Extra,

    /// <summary>一族的子菜单（Id = 节名）：那一节的动作，后面接这一节里的开关（复制即译）。</summary>
    Submenu,

    /// <summary>自己画子菜单的三个。</summary>
    Reminders,
    StatusScreen,
    KeepAwake,

    /// <summary>在「X」中停用 / 恢复快捷键（有最后一个外部应用时才画得出来）。</summary>
    HotKeyBlock,
    Separator,
}

public sealed record TrayEntry(TrayEntryKind Kind, string Id = "", IReadOnlyList<string>? Actions = null, IReadOnlyList<string>? Extras = null);

/// <summary>
/// 排菜单要看的此刻的样子：Sections 是 ActionSections.Visible 给的（关着的功能不在）；Live 正在录的（record / audioRecord，菜单上是
/// 「停止…」）；Pauses 录着、能暂停（列「暂停 / 继续」）；Pins 有钉图。
/// </summary>
public sealed record TrayMenuState(IReadOnlyList<ActionSection> Sections)
{
    public IReadOnlyList<string> Live { get; init; } = Array.Empty<string>();

    public bool Pauses { get; init; }

    public bool Pins { get; init; }

    /// <summary>排着粘贴队列（PLAN-v40 R201）：最上面列「粘贴下一条」「停止粘贴队列」。</summary>
    public bool PasteQueue { get; init; }
}

public static class TrayMenuLayout
{
    public const string PinsToggle = "pins-toggle";
    public const string PinsClose = "pins-close";
    public const string CopyTranslate = "copy-translate";
    public const string PauseClipboard = "pause-clipboard";

    /// <summary>停止粘贴队列（PLAN-v40 R201，mac MenuExtra.stopPasteQueue）：排着时在最上面。</summary>
    public const string StopPasteQueue = "stop-paste-queue";
    public const string Settings = "settings";
    public const string About = "about";
    public const string Updates = "updates";
    public const string Quit = "quit";

    /// <summary>最上面的四个（mac top）：新装默认开的四个功能各一项，都有默认快捷键。</summary>
    public static readonly IReadOnlyList<string> Top = new[] { "clipboard", "launcher", "screenshot", "selectionTranslate" };

    /// <summary>托盘里不列的：打开主界面（就是托盘图标的左键；mac 也不列那一节）；切换窗口的三项（要按住修饰键连按，点开没有可松的键，PLAN-v55，mac 同）。</summary>
    public static readonly IReadOnlySet<string> Unlisted = new HashSet<string>(StringComparer.Ordinal)
    {
        "home", "windowSwitcher", "windowSwitcherApp", "windowSwitcherScreen",
    };

    public static List<TrayEntry> Entries(TrayMenuState state)
    {
        var result = new List<TrayEntry>();

        void Group(IEnumerable<TrayEntry> entries)
        {
            var list = entries.ToList();
            if (list.Count == 0)
            {
                return;
            }

            if (result.Count > 0)
            {
                result.Add(new TrayEntry(TrayEntryKind.Separator));
            }

            result.AddRange(list);
        }

        // 暂停 / 继续录制只在录着时列，粘贴下一条只在排着粘贴队列时列，钉图两项只在有钉图时列（mac ActionState.lists）
        bool Lists(string action) => !Unlisted.Contains(action) && (action != "recordPause" || state.Pauses) &&
                                     (action != "pasteNext" || state.PasteQueue) && (action is not ("pinsToggle" or "pinsClose") || state.Pins);

        // ① 正在进行的
        var live = state.Live.Select(action => new TrayEntry(TrayEntryKind.Action, action)).ToList();
        if (state.Live.Count > 0 && state.Pauses)
        {
            live.Add(new TrayEntry(TrayEntryKind.Action, "recordPause"));
        }

        if (state.Pins)
        {
            live.Add(new TrayEntry(TrayEntryKind.Extra, PinsToggle));
            live.Add(new TrayEntry(TrayEntryKind.Extra, PinsClose));
        }

        if (state.PasteQueue)
        {
            live.Add(new TrayEntry(TrayEntryKind.Action, "pasteNext"));
            live.Add(new TrayEntry(TrayEntryKind.Extra, StopPasteQueue));
        }

        Group(live);

        // ② 四个常用
        var sections = state.Sections.Where(section => !section.Actions.SequenceEqual(new[] { "home" })).ToList();
        var visible = sections.SelectMany(section => section.Actions).ToHashSet(StringComparer.Ordinal);
        Group(Top.Where(visible.Contains).Select(action => new TrayEntry(TrayEntryKind.Action, action)));

        // ③ 每一族一行
        var families = new List<TrayEntry>();
        foreach (var section in sections)
        {
            // 提醒、状态屏、保持唤醒：自己画的子菜单
            var own = section.Actions.Count != 1
                ? null
                : section.Actions[0] switch
                {
                    "reminderNew" => new TrayEntry(TrayEntryKind.Reminders),
                    "statusScreen" => new TrayEntry(TrayEntryKind.StatusScreen),
                    "keepAwake" => new TrayEntry(TrayEntryKind.KeepAwake),
                    _ => null,
                };
            if (own is not null)
            {
                families.Add(own);
                continue;
            }

            var actions = section.Actions.Where(Lists).ToList();
            // 节里的开关只剩复制即译（暂停记录剪贴板在下面那一组，钉图两项在最上面）：跟着有划词翻译的那一节（翻译开着）
            var extras = section.Actions.Contains("selectionTranslate") ? new[] { CopyTranslate } : Array.Empty<string>();
            // 只有一项不在最上面那组：单列它（一个动作的节；剪贴板与启动器里的「片段」——不为它开一个把上面两项再列一遍的子菜单）。
            // 排着队时的「粘贴下一条」已经在①里，不为它把剪贴板那一节开成子菜单
            var rest = actions.Where(action => !Top.Contains(action) && action != "pasteNext").ToList();
            if (extras.Length == 0 && rest.Count == 0)
            {
                continue;
            }

            families.Add(rest.Count == 1 && extras.Length == 0
                ? new TrayEntry(TrayEntryKind.Action, rest[0])
                : new TrayEntry(TrayEntryKind.Submenu, section.Title, actions, extras));
        }

        Group(families);

        // ④ 两个开关那一组（停用快捷键那一项画不出来时组照样留着，画的时候不留连着的分隔线）
        var toggles = new List<TrayEntry>();
        if (visible.Contains("clipboard"))
        {
            toggles.Add(new TrayEntry(TrayEntryKind.Extra, PauseClipboard));
        }

        toggles.Add(new TrayEntry(TrayEntryKind.HotKeyBlock));
        Group(toggles);

        // ⑤ 设置那一组：退出排在最后（速查表只在启动器里，同 mac）
        Group(new[] { Settings, About, Updates, Quit }.Select(id => new TrayEntry(TrayEntryKind.Extra, id)));
        return result;
    }
}
